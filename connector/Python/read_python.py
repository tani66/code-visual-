"""Reads Python files for the Connector. The files are only read, never run.

The Connector explains C# code. So that Python code gets the same simple sentences, every function is written once more
in the form of C#: "if order is None:" becomes "if (order == null)". This text is only for the Connector to read. It is
never run, and the screen always shows the real Python code. "#line" keeps the line numbers of the real file.

Gets {"files": [...], "modules": [...]} and answers with one entry per file.
"""

import ast
import json
import os
import re
import sys

_HERE = os.path.dirname(os.path.abspath(__file__))
# After a build find_app.py is next to this file. Before, it is in its own folder.
sys.path[:0] = [_HERE, os.path.join(_HERE, "..", "..", "recorder-python")]
import find_app  # noqa: E402

FILE_CLASS = "File_"
"""The class that holds the functions of a file that are in no class."""

_FUNCTIONS = (ast.FunctionDef, ast.AsyncFunctionDef)
_KEYWORDS = set("""abstract as base bool byte case catch char checked class const decimal default delegate do double enum event explicit
extern false finally fixed float foreach goto implicit in int interface internal is lock long namespace new null object operator out override
params private protected public readonly ref return sbyte sealed short sizeof stackalloc static string struct switch this throw true try typeof
uint ulong unchecked unsafe ushort using virtual void volatile while if else for break continue""".split())

# Which answer of the C# frameworks says the same.
_ANSWERS = {200: "Ok", 201: "Created", 202: "Accepted", 204: "NoContent", 400: "BadRequest", 401: "Unauthorized", 403: "Forbid",
            404: "NotFound", 405: "Problem", 409: "Conflict", 422: "ValidationProblem"}
_ERRORS = {"Http404": 404, "NotFound": 404, "PermissionDenied": 403, "NotAuthenticated": 401, "AuthenticationFailed": 401, "ValidationError": 400,
           "ParseError": 400, "BadRequest": 400, "Unauthorized": 401, "Forbidden": 403, "Conflict": 409, "RequestValidationError": 422}
_RESPONSES = {"jsonify", "JsonResponse", "JSONResponse", "Response", "HttpResponse", "make_response", "ORJSONResponse"}

# Parts of a database search that stay a search, and parts that end it.
_SEARCH = {"filter": "Where", "filter_by": "Where", "where": "Where", "exclude": "Where", "having": "Where", "order_by": "OrderBy",
           "group_by": "GroupBy", "limit": "Take"}
_SEARCH_PLAIN = {"options", "select_related", "prefetch_related", "values", "values_list", "distinct", "only", "defer", "with_for_update", "join",
                 "outerjoin", "offset", "execution_options", "returning", "scalars", "unique", "mappings", "select_from", "annotate", "using",
                 "select_for_update", "on_conflict_do_nothing", "yield_per", "active"}
_SEARCH_END = {"all": "ToList", "fetchall": "ToList", "to_list": "ToList", "iterator": "ToList", "first": "FirstOrDefault", "one": "FirstOrDefault",
               "one_or_none": "FirstOrDefault", "get": "FirstOrDefault", "aget": "FirstOrDefault", "scalar": "FirstOrDefault", "scalar_one": "FirstOrDefault",
               "scalar_one_or_none": "FirstOrDefault", "fetchone": "FirstOrDefault", "last": "LastOrDefault", "earliest": "FirstOrDefault",
               "latest": "LastOrDefault", "get_or_404": "FirstOrDefault", "first_or_404": "FirstOrDefault", "count": "Count", "exists": "Any",
               "aexists": "Any", "acount": "Count", "update": "ExecuteUpdate", "aupdate": "ExecuteUpdate", "delete": "ExecuteDelete", "adelete": "ExecuteDelete",
               "create": "Add", "acreate": "Add", "bulk_create": "AddRange", "get_or_create": "FirstOrDefault", "update_or_create": "ExecuteUpdate"}
_DATABASE = re.compile(r"(^|_)(db|session|conn|connection|cursor|cur|uow)$|session$|^db", re.I)
_YES_NO = re.compile(r"^(is|has|can|was|should|must|allow|needs?|use|enable)_|(^|_)(enabled|disabled|active|valid|allowed|ok|success|found|debug|verified|deleted|paid|done|exists?)$", re.I)


class Reader:
    """Writes one file in the form of C#."""

    def __init__(self, path, tree, source, modules):
        self.tree, self.modules = tree, modules
        self.stem = os.path.basename(path)[:-3]
        self.lines = source.splitlines()
        self.out = []
        self.imported = {}
        """Functions that come from another file of the project: the name, and the file they are in."""
        self.uses_django = False
        self.known = set()
        self.in_class = False

    def write(self):
        fields = self._imports()
        body = self.tree.body
        functions = list(self._functions(body, in_class=False))
        text = ast.get_docstring(self.tree)
        if functions or text or not any(isinstance(n, ast.ClassDef) for n in body):
            fields += [t.id for n in body if isinstance(n, ast.Assign) for t in n.targets if isinstance(t, ast.Name)]
            fields += [name for f in functions for name in _injected(f)] + self._class_names()
            self._class(FILE_CLASS, [], text, 1, len(self.lines) or 1, fields, functions, in_class=False)
        for node in ast.walk(self.tree):
            if isinstance(node, ast.ClassDef):
                self._user_class(node)
        return "\n".join(self.out)

    def _class_names(self):
        return [n.name for n in ast.walk(self.tree) if isinstance(n, ast.ClassDef)]

    # The outer parts of a file

    def _imports(self):
        fields = []
        for node in ast.walk(self.tree):
            if isinstance(node, ast.Import):
                names = [alias.name for alias in node.names]
                fields += [alias.asname or alias.name.split(".")[0] for alias in node.names]
            elif isinstance(node, ast.ImportFrom):
                module = node.module or ""
                names = [module] + [f"{module}.{alias.name}" for alias in node.names] if node.level == 0 else []
                is_own = node.level > 0 or module.split(".")[0] in self.modules
                for alias in node.names:
                    name = alias.asname or alias.name
                    if is_own and module and alias.name.islower() and alias.name not in self.modules:
                        self.imported[name] = module.split(".")[-1]
                        fields.append(module.split(".")[-1])
                    else:
                        fields.append(name)
            else:
                continue
            self.uses_django |= any(n.split(".")[0] in ("django", "rest_framework") for n in names)
            for name in names:
                if name.strip(".") and "*" not in name:
                    self._put(f"using {'.'.join(_id(part) for part in name.split('.') if part)};")
        return fields

    def _functions(self, body, in_class):
        """The functions of a file or class. A function inside another function counts as one of its own."""
        for node in body:
            if isinstance(node, _FUNCTIONS):
                yield node
                yield from self._functions(node.body, in_class)
            elif not isinstance(node, ast.ClassDef):
                for inner in ("body", "orelse", "finalbody"):
                    yield from self._functions([n for n in getattr(node, inner, None) or [] if isinstance(n, ast.stmt)], in_class)

    def _user_class(self, node):
        functions = [n for n in node.body if isinstance(n, _FUNCTIONS)]
        fields = [t.attr for f in functions for n in ast.walk(f) if isinstance(n, (ast.Assign, ast.AnnAssign))
                  for t in (n.targets if isinstance(n, ast.Assign) else [n.target]) if isinstance(t, ast.Attribute) and _is_self(t.value)]
        fields += [t.id for n in node.body if isinstance(n, (ast.Assign, ast.AnnAssign))
                   for t in (n.targets if isinstance(n, ast.Assign) else [n.target]) if isinstance(t, ast.Name)]
        fields += list(self.imported.values()) + [name for f in functions for name in _injected(f)] + self._class_names()
        name = self._qualified(node)
        self._class(name, [_last_name(b) for b in node.bases], ast.get_docstring(node), node.lineno, node.end_lineno, ["_" + f for f in fields] + fields, functions, in_class=True)

    def _qualified(self, node):
        """A class inside a class has both names: "Order.Meta" is written as "Order__Meta"."""
        for outer in ast.walk(self.tree):
            if isinstance(outer, ast.ClassDef) and node in outer.body:
                return f"{self._qualified(outer)}__{node.name}"
        return node.name

    def _class(self, name, bases, text, start, end, fields, functions, in_class):
        self._summary(text)
        self._at(start)
        base = ", ".join(_id(b) for b in bases if b)
        self._put(f"class {_id(name)}{' : ' + base if base else ''}")
        self._put("{")
        for field in dict.fromkeys(fields):
            self._put(f"object {_id(field)};")
        for function in functions:
            self._function(function, in_class)
        self._at(end)
        self._put("}")

    def _function(self, node, in_class):
        given = node.args
        names = [a.arg for a in given.posonlyargs + given.args]
        self.in_class = in_class
        self.me = None
        if in_class and names and not any(_last_name(d) == "staticmethod" for d in node.decorator_list):
            self.me = names.pop(0)
        names += [given.vararg.arg] if given.vararg else []
        names += [a.arg for a in given.kwonlyargs] + ([given.kwarg.arg] if given.kwarg else [])
        self.known = set(names)

        gives = any(isinstance(n, ast.Return) and n.value is not None for n in _own_nodes(node))
        self._summary(ast.get_docstring(node))
        self._at(node.lineno)
        self._put(f"public {'object' if gives else 'void'} {_id(node.name)}({', '.join('object ' + _id(n) for n in names)})")
        body = node.body[1:] if _is_text(node.body[0]) else node.body
        self._block(body, node.end_lineno, body[0].lineno if body else node.end_lineno)

    def _summary(self, text):
        """The first part of the author's text. The list of arguments below it is not a sentence."""
        if not text:
            return
        first = re.split(r"\n\s*(?:Args|Arguments|Parameters|Params|Returns?|Raises|Yields|Examples?|Usage|Notes?|Attributes)\s*:?\s*\n|\n\s*:\w+|\n\s*(?:>>>|---)", text)[0]
        words = " ".join(first.split()).replace("`", "")
        if words:
            words = words if words[-1] in ".!?:" else words + "."
            self._put("/// <summary>" + words.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;") + "</summary>")

    # Statements

    def _put(self, text):
        self.out.append(text)

    def _at(self, line):
        self._put(f"#line {line}")

    def _block(self, body, end, start=None):
        self._at(start or body[0].lineno)
        self._put("{")
        for statement in body:
            self._statement(statement)
        self._at(end)
        self._put("}")

    def _comment(self, node):
        """The author's own comment right above a line."""
        above, line = [], node.lineno - 2
        while line >= 0 and self.lines[line].strip().startswith("#"):
            above.insert(0, self.lines[line].strip().lstrip("#").strip())
            line -= 1
        for text in above:
            if text and not re.match(r"(noqa|type:|pylint|fmt:|region|endregion|[-=#*]{3})", text):
                self._put(f"// {text}")

    def _simple(self, node, text):
        """One line of C# that begins and ends where the Python statement does."""
        self._comment(node)
        self._at(node.lineno)
        self._put(text)
        self._at(node.end_lineno)
        self._put(";")

    def _head(self, node, text):
        self._comment(node)
        self._at(node.lineno)
        self._put(text)

    def _statement(self, node):
        method = getattr(self, "_do_" + type(node).__name__, None)
        if method:
            method(node)

    def _do_Expr(self, node):
        if isinstance(node.value, (ast.Yield, ast.YieldFrom)):
            self._simple(node, f"yield return {self.value(node.value.value) if node.value.value else 'null'}")
        elif isinstance(node.value, ast.Call) and _last_name(node.value.func) == "abort" and node.value.args and _status(node.value.args[0]):
            status, *texts = node.value.args
            self._simple(node, f"return {_ANSWERS.get(_status(status), 'Problem')}({', '.join(self.value(t) for t in texts)})")
        elif not isinstance(node.value, ast.Constant):
            self._simple(node, self.value(node.value))

    def _do_Assign(self, node):
        self._set(node, node.targets[0], node.value)

    def _do_AnnAssign(self, node):
        if node.value is not None:
            self._set(node, node.target, node.value)

    def _set(self, node, target, value):
        if isinstance(target, ast.Name):
            is_new = target.id not in self.known
            self.known.add(target.id)
            self._simple(node, f"{'var ' if is_new else ''}{_id(target.id)} = {self.value(value)}")
        elif isinstance(target, (ast.Tuple, ast.List)):
            self._simple(node, f"({', '.join(self.value(t) for t in target.elts)}, _) = {self.value(value)}")
        else:
            self._simple(node, f"{self.value(target)} = {self.value(value)}")

    def _do_AugAssign(self, node):
        sign = {ast.Add: "+", ast.Sub: "-", ast.Mult: "*", ast.Div: "/"}.get(type(node.op), "|")
        target = self.value(node.target)
        if sign == "+" and isinstance(node.value, ast.Constant) and node.value.value == 1:
            self._simple(node, f"{target}++")
        else:
            self._simple(node, f"{target} {sign}= {self.value(node.value)}")

    def _do_Return(self, node):
        if node.value is None or isinstance(node.value, ast.Constant) and node.value.value is None:
            self._simple(node, "return")
        else:
            self._simple(node, f"return {self._answer(node.value) or self.value(node.value)}")

    def _do_Raise(self, node):
        if node.exc is None:
            self._simple(node, "throw")
            return
        name = _last_name(node.exc.func if isinstance(node.exc, ast.Call) else node.exc)
        given = node.exc.args if isinstance(node.exc, ast.Call) else []
        keywords = {k.arg: k.value for k in node.exc.keywords} if isinstance(node.exc, ast.Call) else {}
        status = _status(keywords.get("status_code") or (given[0] if given else None)) if name in ("HTTPException", "HTTPError", "APIException") else _ERRORS.get(name)
        texts = [keywords.get("detail") or keywords.get("message")] + [g for g in given if _status(g) is None]
        text = next((self.value(t) for t in texts if t is not None), "")
        if status:
            self._simple(node, f"return {_ANSWERS.get(status, 'Problem')}({text})")
        else:
            # "OrderNotFoundError" says enough without its last word. "ValueError" does not.
            plain = re.sub("(Error|Exception)$", "", name)
            self._simple(node, f"throw new {_id(plain if re.search('[a-z][A-Z]', plain) else name or 'Error')}({text})")

    def _do_Assert(self, node):
        self._simple(node, f"if (!({self.check(node.test)})) throw new Assertion()")

    def _do_If(self, node, word="if"):
        self._head(node, f"{word} ({self.check(node.test)})")
        self._block(node.body, node.body[-1].end_lineno)
        if len(node.orelse) == 1 and isinstance(node.orelse[0], ast.If) and self.lines[node.orelse[0].lineno - 1].strip().startswith("elif"):
            self._do_If(node.orelse[0], "else if")
        elif node.orelse:
            self._at(max(node.body[-1].end_lineno + 1, node.orelse[0].lineno - 1))
            self._put("else")
            self._block(node.orelse, node.orelse[-1].end_lineno)

    def _do_For(self, node):
        source, target = node.iter, node.target
        if isinstance(source, ast.Call) and isinstance(source.func, ast.Name) and source.args:
            if source.func.id == "enumerate" and isinstance(target, ast.Tuple):
                source, target = source.args[0], target.elts[-1]
            elif source.func.id in ("zip", "reversed", "tqdm"):
                source = source.args[0]
            elif source.func.id == "range":
                self._head(node, "for (;;)")
                self._block(node.body, node.body[-1].end_lineno)
                return
        name = target.id if isinstance(target, ast.Name) else "_".join(t.id for t in getattr(target, "elts", []) if isinstance(t, ast.Name)) or "item"
        self.known.add(name)
        self._head(node, f"foreach (var {_id(name)} in {self.value(source)})")
        self._block(node.body, node.body[-1].end_lineno)
        for statement in node.orelse:
            self._statement(statement)

    _do_AsyncFor = _do_For

    def _do_While(self, node):
        self._head(node, f"while ({self.check(node.test)})")
        self._block(node.body, node.body[-1].end_lineno)

    def _do_Try(self, node):
        self._head(node, "try")
        body = node.body + node.orelse
        self._block(body, body[-1].end_lineno)
        for rescue in node.handlers:
            kind = rescue.type.elts[0] if isinstance(rescue.type, ast.Tuple) else rescue.type
            self._head(rescue, f"catch ({_id(_last_name(kind))} {_id(rescue.name or 'error')})" if kind is not None else "catch")
            self._block(rescue.body, rescue.body[-1].end_lineno)
        if node.finalbody:
            self._at(max(node.finalbody[0].lineno - 1, 1))
            self._put("finally")
            self._block(node.finalbody, node.finalbody[-1].end_lineno)

    _do_TryStar = _do_Try

    def _do_With(self, node):
        first = node.items[0].context_expr
        name = _last_name(first.func if isinstance(first, ast.Call) else first)
        if name in ("atomic", "begin", "begin_nested", "transaction"):
            self._comment(node)
            self._at(node.lineno)
            self._put("db.BeginTransaction();")
            for statement in node.body:
                self._statement(statement)
            return
        if "lock" in name.lower():
            self._head(node, f"lock ({self.value(first)})")
        else:
            held = node.items[0].optional_vars
            self._head(node, f"using (var {_id(held.id) if isinstance(held, ast.Name) else 'held'} = {self.value(first)})")
            self.known |= {held.id} if isinstance(held, ast.Name) else set()
        self._block(node.body, node.body[-1].end_lineno)

    _do_AsyncWith = _do_With

    def _do_Match(self, node):
        self._head(node, f"switch ({self.value(node.subject)})")
        self._at(node.cases[0].pattern.lineno)
        self._put("{")
        for case in node.cases:
            self._at(case.pattern.lineno)
            pattern = case.pattern
            if isinstance(pattern, ast.MatchValue):
                self._put(f"case {self.value(pattern.value)}:")
            elif isinstance(pattern, ast.MatchAs) and pattern.pattern is None:
                self._put("default:")
            else:
                self._put("case var found when true:")
            for statement in case.body:
                self._statement(statement)
            self._put("break;")
        self._at(node.end_lineno)
        self._put("}")

    def _do_Break(self, node):
        self._simple(node, "break")

    def _do_Continue(self, node):
        self._simple(node, "continue")

    # Values

    def value(self, node):
        method = getattr(self, "_of_" + type(node).__name__, None)
        return method(node) if method else "Something()"

    def _of_Constant(self, node):
        value = node.value
        if value is None:
            return "null"
        if isinstance(value, bool):
            return "true" if value else "false"
        if isinstance(value, str):
            return _quote(value)
        if isinstance(value, (int, float)):
            return repr(value)
        return "default"

    def _of_JoinedStr(self, node):
        parts = [_quote(p.value)[1:-1].replace("{", "{{").replace("}", "}}") if isinstance(p, ast.Constant) else "{x}" for p in node.values]
        return f'$"{"".join(parts)}"'

    def _of_Name(self, node):
        return "this" if node.id == self.me else _id(node.id)

    def _of_Attribute(self, node):
        if _is_self(node.value) and self.in_class:
            return _id("_" + node.attr.lstrip("_"))
        return f"{self.value(node.value)}.{_id(node.attr)}"

    def _of_Await(self, node):
        return f"await {self.value(node.value)}"

    def _of_NamedExpr(self, node):
        self.known.add(node.target.id)
        return self.value(node.value)

    def _of_Starred(self, node):
        return self.value(node.value)

    def _of_Tuple(self, node):
        return f"[{', '.join(self.value(e) for e in node.elts)}]"

    _of_List = _of_Set = _of_Tuple

    def _of_Dict(self, node):
        parts = []
        for i, (key, value) in enumerate(zip(node.keys, node.values)):
            name = key.value if isinstance(key, ast.Constant) and isinstance(key.value, str) and key.value.isidentifier() else f"part{i}"
            parts.append(f"{_id(name)} = {self.value(value)}")
        return f"new {{ {', '.join(parts)} }}"

    def _of_Lambda(self, node):
        name = node.args.args[0].arg if node.args.args else "_"
        return f"{_id(name)} => {self.value(node.body)}"

    def _of_IfExp(self, node):
        return f"(({self.check(node.test)}) ? {self.value(node.body)} : {self.value(node.orelse)})"

    def _of_BoolOp(self, node):
        if isinstance(node.op, ast.And) and not any(isinstance(v, (ast.Compare, ast.UnaryOp)) for v in node.values):
            return f"(({self.check(node.values[0])}) ? {self.value(node.values[-1])} : null)"
        if any(isinstance(v, (ast.Compare, ast.UnaryOp)) for v in node.values):
            return self.check(node)
        # "name or 'nobody'": the second one is used when the first one is empty.
        return f"({' ?? '.join(self.value(v) for v in node.values)})"

    def _of_UnaryOp(self, node):
        if isinstance(node.op, ast.Not):
            return self.check(node)
        return f"{'-' if isinstance(node.op, ast.USub) else ''}{self.value(node.operand)}"

    def _of_BinOp(self, node):
        if isinstance(node.op, ast.Mod) and isinstance(node.left, ast.Constant) and isinstance(node.left.value, str):
            return f"${_quote(re.sub('[{}]', '', node.left.value))}"
        sign = {ast.Add: "+", ast.Sub: "-", ast.Mult: "*", ast.Div: "/", ast.FloorDiv: "/", ast.Mod: "%"}.get(type(node.op), "|")
        return f"({self.value(node.left)} {sign} {self.value(node.right)})"

    def _of_Compare(self, node):
        return self.check(node)

    def _of_Subscript(self, node):
        key = node.slice
        if isinstance(key, ast.Constant) and isinstance(key.value, str) and key.value.isidentifier():
            return f"{self.value(node.value)}.{_id(key.value)}"
        if isinstance(key, ast.Constant) and key.value == 0:
            if isinstance(node.value, ast.Call) and _table_chain(node.value) is not None:
                return self.value(node.value)  # The first column of a row that was found.
            return f"{self.value(node.value)}.First()"
        if isinstance(key, ast.UnaryOp) and isinstance(key.operand, ast.Constant) and key.operand.value == 1:
            return f"{self.value(node.value)}.Last()"
        if isinstance(key, ast.Slice):
            return f"{self.value(node.value)}.Take(1)"
        return f"{self.value(node.value)}[{self.value(key)}]"

    def _of_ListComp(self, node):
        first = node.generators[0]
        name = _id(first.target.id) if isinstance(first.target, ast.Name) else "item"
        text = self.value(first.iter)
        if first.ifs:
            text += f".Where({name} => {' && '.join(self.check(c) for c in first.ifs)})"
        if not isinstance(node.elt, ast.Name):
            text += f".Select({name} => {self.value(node.elt)})"
        return f"{text}.ToList()"

    _of_SetComp = _of_GeneratorExp = _of_ListComp

    def _of_DictComp(self, node):
        return f"{self.value(node.generators[0].iter)}.ToDictionary(item => item)"

    def _of_Call(self, node):
        return self._database(node) or self._well_known(node) or self._call(node)

    def _call(self, node):
        function = node.func
        given = self._given(node)
        if isinstance(function, ast.Name):
            if function.id in self.imported and function.id not in self.known:
                return f"{_id(self.imported[function.id])}.{_id(function.id)}({given})"
            if re.match(r"[A-Z]\w*[a-z]", function.id):
                return f"new {_id(function.id)}({given})"
            return f"{_id(function.id)}({given})"
        if isinstance(function, ast.Attribute):
            if _is_self(function.value) or isinstance(function.value, ast.Call) and _last_name(function.value.func) == "super":
                return f"this.{_id(function.attr)}({given})"
            if re.match(r"[A-Z]\w*[a-z]", function.attr):
                return f"new {_id(function.attr)}({given})"
            made_here = isinstance(function.value, ast.Call) and isinstance(function.value.func, ast.Name) and function.value.func.id[:1].isupper()
            owner = "db" if _is_database(function.value) else _id(function.value.func.id) if made_here else self.value(function.value)
            return f"{owner}.{_id(function.attr)}({given})"
        return "Something()"

    def _given(self, node):
        return ", ".join([self.value(a) for a in node.args] + [f"{_id(k.arg)}: {self.value(k.value)}" if k.arg else self.value(k.value) for k in node.keywords])

    def _well_known(self, node):
        """Functions of Python itself, written as the C# ones that mean the same."""
        function, given = node.func, node.args
        name = _last_name(function)
        owner = function.value if isinstance(function, ast.Attribute) else None
        first = given[0] if given else None

        if owner is None:
            if first is not None:
                if name == "len":
                    return f"{self.value(first)}.Count"
                if name in ("str", "int", "float", "bool", "Decimal", "dict", "list", "tuple", "set", "iter") and len(given) == 1:
                    return self.value(first)
                if name in ("sum", "min", "max", "any", "all") and len(given) == 1:
                    return f"{re.sub(r'[.]ToList[(][)]$', '', self.value(first))}.{name.capitalize()}()"
                if name == "sorted":
                    return f"{re.sub(r'[.]ToList[(][)]$', '', self.value(first))}.OrderBy(x => x).ToList()"
                if name == "isinstance":
                    return f"{self.value(first)}.IsRightKind()"
                if name in ("uuid4", "uuid1"):
                    return "Guid.NewGuid()"
            if name in ("uuid4", "uuid1"):
                return "Guid.NewGuid()"
            if name == "print":
                return f"logger.LogInformation({self._given(node)})"
            if name == "get_object_or_404" and first is not None:
                return f"({_table(first)}.FirstOrDefault() ?? throw new NotFound())"
            return None

        if name in ("now", "utcnow", "today") and not isinstance(owner, ast.Call):
            return "DateTime.UtcNow"
        if name in ("uuid4", "uuid1"):
            return "Guid.NewGuid()"
        if name in ("debug", "info", "warning", "error", "exception", "critical", "warn") and "log" in _last_name(owner).lower():
            return f"logger.Log{name.capitalize()}({self._given(node)})"
        if name == "format" and isinstance(owner, ast.Constant):
            return f"${_quote(re.sub('[{}]', '', str(owner.value)))}"
        if name == "get" and isinstance(first, ast.Constant) and isinstance(first.value, str) and first.value.isidentifier() and len(given) <= 2:
            text = f"{self.value(owner)}.{_id(first.value)}"
            return f"({text} ?? {self.value(given[1])})" if len(given) == 2 else text
        if name in ("append", "add") and first is not None and not _is_database(owner):
            return f"{self.value(owner)}.Add({self.value(first)})"
        if name == "extend" and first is not None:
            return f"{self.value(owner)}.AddRange({self.value(first)})"
        if name in ("strip", "lower", "upper", "model_dump", "dict", "copy") and not given:
            return self.value(owner)
        return None

    def _answer(self, node):
        """return jsonify(order), 201   and   return JsonResponse(data, status=404)"""
        status = None
        if isinstance(node, ast.Tuple) and len(node.elts) in (2, 3) and _status(node.elts[1]):
            status, node = _status(node.elts[1]), node.elts[0]
        name = _last_name(node.func) if isinstance(node, ast.Call) else ""
        if name in _RESPONSES:
            keywords = {k.arg: k.value for k in node.keywords}
            status = status or _status(keywords.get("status_code") or keywords.get("status")) or 200
            node = node.args[0] if node.args else keywords.get("content")
        if status is None:
            return None
        if node is not None and not isinstance(node, ast.Call):
            # {"count": Order.objects.count()}: the search says more than the frame around it.
            node = next((n for n in ast.walk(node) if isinstance(n, ast.Call) and _table_chain(n) is not None), node)
        inside = self.value(node) if node is not None else ""
        # "await" shows that the real work is inside: return Ok(await orders.Save()).
        return f"{_ANSWERS.get(status, 'Problem' if status >= 400 else 'Ok')}({'await ' if isinstance(node, ast.Call) and not inside.startswith('await') else ''}{inside})"

    # Databases

    def _database(self, node):
        """SQLAlchemy, Django and plain SQL, written the way C# code asks a database."""
        function = node.func
        name = _last_name(function)
        owner = function.value if isinstance(function, ast.Attribute) else None
        first = node.args[0] if node.args else None

        if owner is not None and (_is_database(owner) or _last_name(owner) == "transaction"):
            simple = {"commit": "db.SaveChanges()", "rollback": "db.Rollback()", "begin": "db.BeginTransaction()"}.get(name)
            if simple:
                return simple
        if owner is not None and _is_database(owner):
            if name in ("add", "add_all", "merge", "bulk_save_objects") and first is not None:
                return f"db.Add({self.value(first)})"
            if name == "delete" and first is not None:
                return f"db.Remove({self.value(first)})"
        if self.uses_django and owner is not None and not node.args and name in ("save", "asave", "delete", "adelete") and _table_chain(owner) is None:
            return "db.SaveChanges()" if "save" in name else f"db.Remove({'it' if _is_self(owner) else self.value(owner)})"
        return self._search(node)

    def _search(self, node):
        chain = _table_chain(node)
        if chain is None:
            return self._kept_search(node)
        table, calls = chain
        text, ended = table, False
        for i, (name, call) in enumerate(calls):
            is_last = i == len(calls) - 1
            if name in _SEARCH:
                text += f".{_SEARCH[name]}({'1' if name == 'limit' else 'x => x'})"
            elif name in _SEARCH_END and not ended and (is_last or not (name == "all" or name == "get")):
                text += f".{_SEARCH_END[name]}({'new Item()' if _SEARCH_END[name].startswith('Add') else ''})"
                ended = True
        return text

    def _kept_search(self, node):
        """"db.scalars(statement).all()", where the search itself was prepared on an earlier line."""
        calls, inner = [], node
        while isinstance(inner, ast.Call) and isinstance(inner.func, ast.Attribute):
            if _is_database(inner.func.value) and inner.func.attr in ("scalars", "execute", "scalar") and inner.args and isinstance(inner.args[0], ast.Name):
                if inner.func.attr == "scalar":
                    calls.append("first")
                ends = [_SEARCH_END[c] for c in reversed(calls) if c in _SEARCH_END]
                return f"{_id(inner.args[0].id)}.{ends[0]}()" if ends else None
            calls.append(inner.func.attr)
            inner = inner.func.value
        return None

    # Checks

    def check(self, node):
        """A value where Python only asks: is there something?"""
        if isinstance(node, ast.BoolOp):
            sign = " && " if isinstance(node.op, ast.And) else " || "
            return f"({sign.join(self.check(v) for v in node.values)})"
        if isinstance(node, ast.UnaryOp) and isinstance(node.op, ast.Not):
            inner = node.operand
            if _can_be_empty(inner):
                return f"{self.value(inner)} == null"
            return f"!({self.check(inner)})"
        if isinstance(node, ast.Compare):
            return self._compare(node)
        if isinstance(node, ast.NamedExpr):
            self.known.add(node.target.id)
            return f"{self.value(node.value)} != null"
        return f"{self.value(node)} != null" if _can_be_empty(node) else self.value(node)

    def _compare(self, node):
        parts, left = [], node.left
        for sign, right in zip(node.ops, node.comparators):
            a, b = self.value(left), self.value(right)
            if isinstance(sign, (ast.In, ast.NotIn)):
                choices = [self.value(e) for e in right.elts] if isinstance(right, (ast.Tuple, ast.List, ast.Set)) and all(isinstance(e, ast.Constant) for e in right.elts) and right.elts else None
                text = f"{a} is {' or '.join(choices)}" if choices else f"{b}.Contains({a})"
                parts.append(f"!({text})" if isinstance(sign, ast.NotIn) else text)
            else:
                name = {ast.Eq: "==", ast.Is: "==", ast.NotEq: "!=", ast.IsNot: "!=", ast.Lt: "<", ast.Gt: ">", ast.LtE: "<=", ast.GtE: ">="}[type(sign)]
                if isinstance(right, ast.Constant) and isinstance(right.value, bool) and name in ("==", "!="):
                    is_yes = right.value == (name == "==")
                    parts.append(a if is_yes else f"!({a})")
                else:
                    parts.append(f"{a} {name} {b}")
            left = right
        return parts[0] if len(parts) == 1 else f"({' && '.join(parts)})"


# Small questions about the code


def _table_chain(node):
    """The table a search is about, and the calls that follow: db.query(Order).filter(...).first()."""
    calls = []
    while True:
        if isinstance(node, ast.Await):
            node = node.value
        elif isinstance(node, ast.Call) and isinstance(node.func, ast.Attribute):
            name, owner, first = node.func.attr, node.func.value, node.args[0] if node.args else None
            if _is_database(owner):
                if name == "query" and first is not None:
                    return _table(first), calls[::-1]
                if name == "get" and first is not None and len(node.args) > 1:
                    return _table(first), [("first", None)]
                if name in ("execute", "scalars", "scalar", "stream", "executemany", "exec", "fetch", "fetchrow", "fetchval", "fetch_all", "fetch_one") and first is not None:
                    if name in ("scalar", "fetchrow", "fetchval", "fetch_one"):
                        calls.append(("first", None))
                    elif name in ("fetch", "fetch_all"):
                        calls.append(("all", None))
                    inner = _sql(first) or _table_chain(first)
                    return inner and (inner[0], inner[1] + calls[::-1])
            calls.append((name, node))
            node = owner
        elif isinstance(node, ast.Call) and isinstance(node.func, ast.Name) and node.args and node.func.id in ("select", "insert", "update", "delete"):
            table = _table(node.args[0])
            if table is None:
                table = next((_table(c.args[0]) for n, c in calls if n == "select_from" and c is not None and c.args), None)
                calls.append(("count", None))
            end = {"insert": "create", "update": "update", "delete": "delete"}.get(node.func.id)
            return table and (table, calls[::-1] + ([(end, None)] if end else []))
        elif isinstance(node, ast.Attribute) and node.attr in ("objects", "query") and _table(node.value):
            return _table(node.value), calls[::-1]
        else:
            return None


def _table(node):
    """The class "Order" stands for the table with all orders."""
    name = _last_name(node)
    if isinstance(node, ast.Attribute) and isinstance(node.value, ast.Name) and node.value.id[:1].isupper():
        name = node.value.id  # select(Order.id)
    if not name[:1].isupper():
        return None
    return "db." + _many(name)


def _many(name):
    if re.search(r"[^aeiou]y$", name):
        return name[:-1] + "ies"
    return name if name.endswith("s") and not name.endswith("ss") else name + ("es" if re.search(r"(ss|x|ch|sh)$", name) else "s")


def _sql(node):
    """A command written as text: "SELECT id FROM orders"."""
    if isinstance(node, ast.Call) and _last_name(node.func) == "text" and node.args:
        node = node.args[0]
    if isinstance(node, ast.JoinedStr):
        node = next((v for v in node.values if isinstance(v, ast.Constant)), None)
    if not (isinstance(node, ast.Constant) and isinstance(node.value, str)):
        return None
    found = re.match(r"\s*(?:(INSERT)\s+INTO|(UPDATE)|(DELETE)\s+FROM|(SELECT)\b.*?\bFROM)\s+[\"`\[]?(?:\w+\.)?(\w+)", node.value, re.I | re.S)
    if not found:
        return None
    end = "create" if found[1] else "update" if found[2] else "delete" if found[3] else "count" if re.match(r"\s*SELECT\s+COUNT", node.value, re.I) else None
    return "db." + _id(found[5]), [(end, None)] if end else []


def _is_database(node):
    name = _last_name(node)
    # The session of a web framework remembers who is logged in. It is not a database.
    return bool(_DATABASE.search(name)) and not (isinstance(node, ast.Attribute) and _last_name(node.value) == "request")


def _can_be_empty(node):
    """"if order" asks if there is an order. "if is_paid" asks a yes or no question."""
    return isinstance(node, (ast.Name, ast.Attribute, ast.Subscript)) and not _YES_NO.search(_last_name(node)) or (
        isinstance(node, ast.Call) and isinstance(node.func, ast.Attribute) and node.func.attr == "get")


def _status(node):
    """404, or status.HTTP_404_NOT_FOUND, or HTTPStatus.NOT_FOUND."""
    if isinstance(node, ast.Constant) and isinstance(node.value, int) and 100 <= node.value < 600:
        return node.value
    if isinstance(node, ast.Attribute):
        found = re.match(r"HTTP_(\d{3})_", node.attr)
        if found:
            return int(found[1])
        return {"NOT_FOUND": 404, "BAD_REQUEST": 400, "UNAUTHORIZED": 401, "FORBIDDEN": 403, "CONFLICT": 409, "CREATED": 201, "OK": 200, "NO_CONTENT": 204}.get(node.attr)
    return None


def _injected(function):
    """Parameters that FastAPI fills with a part of the app: service = Depends(OrderService)."""
    given = function.args
    pairs = list(zip((given.posonlyargs + given.args)[::-1], given.defaults[::-1])) + list(zip(given.kwonlyargs, given.kw_defaults))
    found = [a.arg for a, d in pairs if isinstance(d, ast.Call) and _last_name(d.func) in ("Depends", "Security")]
    return found + [a.arg for a in given.args + given.kwonlyargs if a.annotation is not None and "Depends" in ast.dump(a.annotation)]


def _last_name(node):
    if isinstance(node, ast.Call):
        return _last_name(node.func)
    if isinstance(node, ast.Subscript):
        return str(node.slice.value) if isinstance(node.slice, ast.Constant) else _last_name(node.value)
    return node.attr if isinstance(node, ast.Attribute) else getattr(node, "id", "")


def _is_self(node):
    return isinstance(node, ast.Name) and node.id in ("self", "cls")


def _is_text(node):
    return isinstance(node, ast.Expr) and isinstance(node.value, ast.Constant) and isinstance(node.value.value, str)


def _own_nodes(function):
    waiting = list(function.body)
    while waiting:
        node = waiting.pop()
        yield node
        if not isinstance(node, (*_FUNCTIONS, ast.Lambda, ast.ClassDef)):
            waiting.extend(ast.iter_child_nodes(node))


def _id(name):
    return "@" + name if name in _KEYWORDS else name


def _quote(text):
    """The text in quotes. Line ends would break the line numbers."""
    return '"' + " ".join(text.replace("\\", "\\\\").replace('"', '\\"').split("\n")).replace("\r", "").replace("\t", " ").replace("\0", "") + '"'


def read(path, modules):
    with open(path, "rb") as file:
        data = file.read()
    try:
        tree = ast.parse(data, path)
        source = data.decode("utf-8-sig", "replace")
        text = Reader(path, tree, source, modules).write()
    except (SyntaxError, ValueError, RecursionError):
        return None  # Someone is probably still typing.
    try:
        app = find_app.look(path, tree)
    except OSError:
        app = None
    return {"code": text, "app": app}


def main():
    sys.stdin.reconfigure(encoding="utf-8")
    sys.stdout.reconfigure(encoding="utf-8")
    question = json.load(sys.stdin)
    modules = set(question["modules"])
    answers = []
    for path in question["files"]:
        try:
            answers.append(read(path, modules))
        except Exception:
            answers.append(None)
    json.dump(answers, sys.stdout)


if __name__ == "__main__":
    main()
