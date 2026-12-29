using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

namespace CodeVisual.Recorder;

/// <summary>
/// .NET's own DispatchProxy breaks every function that takes a Span, because a Span cannot be put in an object.
/// For services with such a function this builds a small class that calls the real function directly and still records it.
/// All other functions of the service go through the normal ServiceProxy.
/// </summary>
internal static class SpanProxy
{
    private static readonly ConcurrentDictionary<Type, Type> Built = new();
    private static readonly MethodInfo Begin = Helper(nameof(ServiceProxy.BeginStep));
    private static readonly MethodInfo Fail = Helper(nameof(ServiceProxy.FailStep));
    private static readonly MethodInfo End = Helper(nameof(ServiceProxy.EndStep));
    private static readonly MethodInfo Size = Helper(nameof(ServiceProxy.Size));

    public static bool IsNeeded(Type service) => FunctionsOf(service).Any(HasSpan);

    public static object Wrap(Type service, object real, object proxy) =>
        Activator.CreateInstance(Built.GetOrAdd(service, Build), real, proxy)!;

    private static IEnumerable<MethodInfo> FunctionsOf(Type service) =>
        service.GetInterfaces().Append(service).SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance));

    private static bool HasSpan(MethodInfo method) =>
        method.GetParameters().Select(p => p.ParameterType).Append(method.ReturnType).Any(t => (t.IsByRef ? t.GetElementType()! : t).IsByRefLike);

    private static Type Build(Type service)
    {
        var functions = FunctionsOf(service).ToList();
        if (functions.Any(f => HasSpan(f) && (f.IsGenericMethod || f.ReturnType.IsByRef)))
            throw new NotSupportedException($"{service.Name} has a function that cannot be recorded.");

        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName($"CodeVisual.Proxy.{service.Name}"), AssemblyBuilderAccess.Run);
        // The service may be internal in its own project.
        var allow = typeof(IgnoresAccessChecksToAttribute).GetConstructor([typeof(string)])!;
        foreach (var name in functions.SelectMany(TypesOf).Append(service).Append(typeof(SpanProxy)).Select(t => t.Assembly.GetName().Name!).Distinct())
            assembly.SetCustomAttribute(new CustomAttributeBuilder(allow, [name]));

        var type = assembly.DefineDynamicModule("main").DefineType($"{service.Name}Proxy", TypeAttributes.Public | TypeAttributes.Sealed, typeof(object), [service]);
        var real = type.DefineField("_real", service, FieldAttributes.Private | FieldAttributes.InitOnly);
        var proxy = type.DefineField("_proxy", service, FieldAttributes.Private | FieldAttributes.InitOnly);

        var create = type.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, [typeof(object), typeof(object)]).GetILGenerator();
        create.Emit(OpCodes.Ldarg_0);
        create.Emit(OpCodes.Call, typeof(object).GetConstructor([])!);
        foreach (var (field, argument) in new[] { (real, OpCodes.Ldarg_1), (proxy, OpCodes.Ldarg_2) })
        {
            create.Emit(OpCodes.Ldarg_0);
            create.Emit(argument);
            create.Emit(OpCodes.Castclass, service);
            create.Emit(OpCodes.Stfld, field);
        }
        create.Emit(OpCodes.Ret);

        foreach (var function in functions)
        {
            var il = Define(type, function);
            if (HasSpan(function))
                CallAndRecord(il, function, real);
            else
                PassOn(il, function, proxy);
        }
        return type.CreateType();
    }

    private static IEnumerable<Type> TypesOf(MethodInfo function) =>
        function.GetParameters().Select(p => p.ParameterType).Append(function.ReturnType).Append(function.DeclaringType!)
            .SelectMany(t => t.IsGenericType ? t.GetGenericArguments().Append(t) : [t]);

    private static ILGenerator Define(TypeBuilder type, MethodInfo function)
    {
        var parameters = function.GetParameters();
        var method = type.DefineMethod(
            $"{function.DeclaringType!.FullName}.{function.Name}",
            MethodAttributes.Private | MethodAttributes.Virtual | MethodAttributes.Final | MethodAttributes.HideBySig | MethodAttributes.NewSlot,
            CallingConventions.HasThis);

        if (function.IsGenericMethod)
        {
            var names = function.GetGenericArguments();
            var own = method.DefineGenericParameters([.. names.Select(n => n.Name)]);
            for (var i = 0; i < own.Length; i++)
                own[i].SetGenericParameterAttributes(names[i].GenericParameterAttributes);
        }
        method.SetSignature(
            function.ReturnType, function.ReturnParameter.GetRequiredCustomModifiers(), function.ReturnParameter.GetOptionalCustomModifiers(),
            [.. parameters.Select(p => p.ParameterType)],
            [.. parameters.Select(p => p.GetRequiredCustomModifiers())],
            [.. parameters.Select(p => p.GetOptionalCustomModifiers())]);
        type.DefineMethodOverride(method, function);
        return method.GetILGenerator();
    }

    private static void PassOn(ILGenerator il, MethodInfo function, FieldInfo target)
    {
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldfld, target);
        for (var i = 1; i <= function.GetParameters().Length; i++)
            il.Emit(OpCodes.Ldarg, (short)i);
        il.Emit(OpCodes.Callvirt, function);
        il.Emit(OpCodes.Ret);
    }

    private static void CallAndRecord(ILGenerator il, MethodInfo function, FieldInfo real)
    {
        var returns = function.ReturnType;
        var step = il.DeclareLocal(typeof(Activity));
        var error = il.DeclareLocal(typeof(Exception));
        var result = returns == typeof(void) ? null : il.DeclareLocal(returns);
        var parameters = function.GetParameters();

        // step = BeginStep(_real, function, [what went in])
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldfld, real);
        il.Emit(OpCodes.Ldtoken, function);
        il.Emit(OpCodes.Ldtoken, function.DeclaringType!);
        il.Emit(OpCodes.Call, typeof(MethodBase).GetMethod(nameof(MethodBase.GetMethodFromHandle), [typeof(RuntimeMethodHandle), typeof(RuntimeTypeHandle)])!);
        il.Emit(OpCodes.Castclass, typeof(MethodInfo));
        il.Emit(OpCodes.Ldc_I4, parameters.Length);
        il.Emit(OpCodes.Newarr, typeof(object));
        for (var i = 0; i < parameters.Length; i++)
        {
            var type = parameters[i].ParameterType;
            var length = type.IsByRefLike ? type.GetProperty("Length", typeof(int))?.GetMethod : null;
            if (type.IsByRef || type.IsPointer || (type.IsByRefLike && length is null))
                continue;
            il.Emit(OpCodes.Dup);
            il.Emit(OpCodes.Ldc_I4, i);
            if (length is not null)
            {
                il.Emit(OpCodes.Ldarga, (short)(i + 1));
                il.Emit(OpCodes.Call, length);
                il.Emit(OpCodes.Call, Size);
            }
            else
            {
                il.Emit(OpCodes.Ldarg, (short)(i + 1));
                il.Emit(OpCodes.Box, type);
            }
            il.Emit(OpCodes.Stelem_Ref);
        }
        il.Emit(OpCodes.Call, Begin);
        il.Emit(OpCodes.Stloc, step);

        il.BeginExceptionBlock();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldfld, real);
        for (var i = 1; i <= parameters.Length; i++)
            il.Emit(OpCodes.Ldarg, (short)i);
        il.Emit(OpCodes.Callvirt, function);
        if (result is not null)
            il.Emit(OpCodes.Stloc, result);
        il.BeginCatchBlock(typeof(Exception));
        il.Emit(OpCodes.Stloc, error);
        il.Emit(OpCodes.Ldloc, step);
        il.Emit(OpCodes.Ldloc, error);
        il.Emit(OpCodes.Call, Fail);
        il.Emit(OpCodes.Rethrow);
        il.EndExceptionBlock();

        // return EndStep(step, function's type, result). A Span as the result is not recorded.
        var recorded = result is not null && !returns.IsByRefLike;
        il.Emit(OpCodes.Ldloc, step);
        il.Emit(OpCodes.Ldtoken, recorded ? returns : typeof(void));
        il.Emit(OpCodes.Call, typeof(Type).GetMethod(nameof(Type.GetTypeFromHandle))!);
        if (recorded)
        {
            il.Emit(OpCodes.Ldloc, result!);
            il.Emit(OpCodes.Box, returns);
        }
        else
        {
            il.Emit(OpCodes.Ldnull);
        }
        il.Emit(OpCodes.Call, End);
        if (recorded)
            il.Emit(OpCodes.Unbox_Any, returns);
        else
            il.Emit(OpCodes.Pop);
        if (result is not null && !recorded)
            il.Emit(OpCodes.Ldloc, result);
        il.Emit(OpCodes.Ret);
    }

    private static MethodInfo Helper(string name) => typeof(ServiceProxy).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!;
}
