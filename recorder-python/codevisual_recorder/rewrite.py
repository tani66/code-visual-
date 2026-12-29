"""Puts one extra line at the start of every function of the user, in memory only, when Python loads the file.

    def save(order):              def save(order):
        check(order)                  with <step>({"order": order}) as step:
        return store(order)               check(order)
                                          return step.done(store(order))

The files on disk stay as they are, and line numbers in errors stay right.
"""

import ast
import builtins
import importlib.machinery
import os
import sys

from . import steps, userfiles

_STEP = "__codevisual_step__"
_FUNCTIONS = (ast.FunctionDef, ast.AsyncFunctionDef)

_ROUTES = {"route", "get", "post", "put", "patch", "delete", "head", "api_route", "view", "action", "api_view"}
# These run very often and say nothing about what the app does.
_SKIP_DECORATORS = {
    "property", "cached_property", "hybrid_property", "setter", "getter", "deleter", "computed_field",
    "validator", "field_validator", "model_validator", "root_validator", "field_serializer", "model_serializer", "validates",
    "overload", "abstractmethod", "fixture", "contextmanager", "asynccontextmanager", "display",
    # These read the code of the function themselves.
    "jit", "njit",
}

_functions = []


def install():
    setattr(builtins, _STEP, _begin)
    sys.meta_path.insert(0, _Finder())


def _begin(number, values):
    return steps.begin(_functions[number], values)


def read(path):
    """The program of a file, with our line added. If that is not possible, the program as it is."""
    with open(path, "rb") as file:
        source = file.read()
    path = os.path.abspath(path)
    known = len(_functions)
    try:
        tree = ast.parse(source, path)
        _add_steps(tree, path)
        return compile(tree, path, "exec", dont_inherit=True)
    except Exception:
        del _functions[known:]
        return compile(source, path, "exec", dont_inherit=True)


def _add_steps(tree, path):
    if "migrations" in path.replace("\\", "/").split("/"):
        return
    for function, classes, nested in _find(tree, [], False):
        if _is_wanted(function, nested):
            _add_step(function, path, ".".join(classes))


def _find(node, classes, nested):
    """Every function, with the classes it is in. Inner ones come first, so the outer ones can still be changed."""
    for child in ast.iter_child_nodes(node):
        if isinstance(child, ast.ClassDef):
            yield from _find(child, classes + [child.name], nested)
        elif isinstance(child, _FUNCTIONS):
            yield from _find(child, classes, True)
            yield child, classes, nested
        else:
            yield from _find(child, classes, nested)


def _is_wanted(function, nested):
    decorators = {_name(d) for d in function.decorator_list}
    if _gives_one_by_one(function):
        return False
    if decorators & _ROUTES:
        return True
    names = {a.arg for a in function.args.args + function.args.kwonlyargs}
    # A function inside a function is usually a helper of a decorator. "call_next" belongs to a middleware.
    if nested or function.name.startswith("_") or decorators & _SKIP_DECORATORS or "call_next" in names:
        return False
    return not _is_trivial(function)


def _name(decorator):
    node = decorator.func if isinstance(decorator, ast.Call) else decorator
    return node.attr if isinstance(node, ast.Attribute) else getattr(node, "id", "")


def _is_trivial(function):
    """Only a comment, "pass", or an error that says "not made yet"."""
    body = function.body[1:] if _has_text(function) else function.body
    if not body:
        return True
    only = body[0]
    return len(body) == 1 and (
        isinstance(only, ast.Pass)
        or isinstance(only, ast.Expr) and isinstance(only.value, ast.Constant)
        or isinstance(only, ast.Raise) and "NotImplemented" in ast.dump(only))


def _gives_one_by_one(function):
    """A function with "yield", such as one that opens and closes a database connection."""
    waiting = list(function.body)
    while waiting:
        node = waiting.pop()
        if isinstance(node, (ast.Yield, ast.YieldFrom)):
            return True
        if not isinstance(node, (*_FUNCTIONS, ast.Lambda, ast.ClassDef)):
            waiting.extend(ast.iter_child_nodes(node))
    return False


def _has_text(function):
    first = function.body[0]
    return isinstance(first, ast.Expr) and isinstance(first.value, ast.Constant) and isinstance(first.value.value, str)


def _add_step(function, path, class_name):
    given = function.args
    names = [a.arg for a in given.posonlyargs + given.args]
    is_static = any(_name(d) == "staticmethod" for d in function.decorator_list)
    if class_name and names and not is_static:
        names = names[1:]  # self or cls
    names += [given.vararg.arg] if given.vararg else []
    names += [a.arg for a in given.kwonlyargs]
    names += [given.kwarg.arg] if given.kwarg else []

    start = 1 if _has_text(function) else 0
    is_route = any(_name(d) in _ROUTES for d in function.decorator_list)
    _functions.append(steps.Function(path, class_name, function.name, len(names), is_route, function.lineno))

    body = function.body[start:]
    for i, statement in enumerate(body):
        body[i] = _Returns().visit(statement)
    first = body[0]
    values = ast.Dict([ast.Constant(n) for n in names], [ast.Name(n, ast.Load()) for n in names])
    call = ast.Call(ast.Name(_STEP, ast.Load()), [ast.Constant(len(_functions) - 1), values], [])
    block = ast.With([ast.withitem(call, ast.Name("_codevisual", ast.Store()))], body)
    ast.copy_location(block, first)
    for node in ast.walk(block.items[0]):
        ast.copy_location(node, first)
    function.body[start:] = [block]


class _Returns(ast.NodeTransformer):
    """Shows every returned value to the step. Functions inside keep their own returns."""

    def visit_Return(self, node):
        if node.value is not None:
            done = ast.Attribute(ast.Name("_codevisual", ast.Load()), "done", ast.Load())
            call = ast.Call(done, [node.value], [])
            for new in (call, done, done.value):
                ast.copy_location(new, node.value)
            node.value = call
        return node

    def _leave(self, node):
        return node

    visit_FunctionDef = visit_AsyncFunctionDef = visit_ClassDef = visit_Lambda = _leave


class _Finder:
    """Python asks this first for every file it loads."""

    def find_spec(self, name, path=None, target=None):
        spec = None
        for finder in sys.meta_path:
            if finder is not self and hasattr(finder, "find_spec"):
                spec = finder.find_spec(name, path, target)
                if spec is not None:
                    break
        try:
            _change(name, spec)
        except Exception:
            pass
        return spec


def _change(name, spec):
    from . import patches
    if spec is None or spec.loader is None:
        return
    if type(spec.loader) is importlib.machinery.SourceFileLoader and userfiles.is_user_file(spec.origin):
        spec.loader = _Loader(spec.loader.name, spec.loader.path)
    elif name in patches.ALL:
        patches.apply_after_loading(name, spec.loader)


class _Loader(importlib.machinery.SourceFileLoader):
    """Loads a file of the user with our line in it. It never writes a __pycache__ folder into the project."""

    def get_code(self, fullname):
        return read(self.path)
