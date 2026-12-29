"""Follows one request at a time: which functions ran, in which order, with what data, and where it failed.

Steps are kept until the request is over and are then sent together.
"""

import inspect
import json
import os
import sys
import time
from contextvars import ContextVar

from . import describe, mask, send, userfiles

INTERNAL, SERVER, CLIENT = 1, 2, 3
_MAX_STEPS = 1500
_PAGE_FILES = {".html", ".js", ".css", ".map", ".ico", ".png", ".jpg", ".jpeg", ".svg", ".webp", ".woff", ".woff2"}
_WEB_VERBS = {"get", "post", "put", "patch", "delete", "head"}

_here = ContextVar("codevisual_here", default=None)


class Function:
    """What is known about one of the user's functions before it runs."""

    __slots__ = ("file", "owner", "name", "parameters", "is_route", "first_line", "hide")

    def __init__(self, file, class_name, name, parameters, is_route, first_line):
        self.file = file
        self.owner = userfiles.short_path(file) + (f":{class_name}" if class_name else "")
        self.name = name
        self.parameters = parameters
        self.is_route = is_route
        self.first_line = first_line
        self.hide = mask.works_with_secrets(self.owner, name)


class Span:
    __slots__ = ("id", "trace_id", "parent_id", "name", "kind", "start", "end", "tags", "failed", "reason", "function")

    def __init__(self, trace_id, parent_id, name, kind, tags):
        self.id = os.urandom(8)
        self.trace_id, self.parent_id = trace_id, parent_id
        self.name, self.kind, self.tags = name, kind, tags
        self.start, self.end = time.time_ns(), None
        self.failed, self.reason, self.function = False, None, None

    def fail(self, reason):
        self.failed, self.reason = True, mask.text(reason or "")


class Log:
    __slots__ = ("time", "severity", "text", "trace_id", "span_id")

    def __init__(self, severity, text, trace_id, span_id):
        self.time, self.severity, self.text, self.trace_id, self.span_id = time.time_ns(), severity, text, trace_id, span_id


class Request:
    """One message from the browser, or one piece of background work, with everything that happened in it."""

    def __init__(self, method=None, path=None):
        self.trace_id = os.urandom(16)
        self.root = Span(self.trace_id, None, f"{method} {path}", SERVER, {"http.request.method": method, "url.path": path})
        self.method, self.path = method, path
        self.spans, self.logs = [self.root], []
        self.controller = None
        self.endpoint = None
        """The function or class that belongs to the address of the message, if the framework told us."""
        self.actions = {}
        self.path_values = {}
        self.problem = None
        """Why the message was refused, if that happened outside of the user's functions."""
        self.result = None
        self.read_input = None
        self.answered = self.closed = False

    def answer(self, status):
        """The browser has its answer. What still runs after this is background work."""
        if not self.answered:
            self.answered = True
            self.root.end = time.time_ns()
            self.root.tags["http.response.status_code"] = status

    def close(self):
        if self.closed:
            return
        self.closed = True
        self.answer(None)
        self._find_controller()
        if not self._is_worth_showing():
            return
        if self.controller and self.read_input:
            self._add_input()
        status = self.root.tags["http.response.status_code"]
        if self.controller and status and status >= 400 and not self.controller.failed:
            self.controller.fail(self.problem or f"The controller returned {status} itself")
        self.root.tags["http.route"] = _route(self.path, self.path_values)
        if status and status >= 400:
            self.root.failed = True
        _send(self)

    def _is_worth_showing(self):
        # OPTIONS is the browser asking for permission. Loading a page's files is not a button's work.
        if self.method == "OPTIONS" or os.path.splitext(self.path)[1].lower() in _PAGE_FILES:
            return False
        # Opening the start page is only worth showing if the backend did something for it.
        return self.path != "/" or len(self.spans) > 2

    def _add_input(self):
        """Flask and Django views get no data as arguments, so it is taken from the message."""
        try:
            query, body = self.read_input()
            data = {**query, **(body if isinstance(body, dict) else {"body": body} if body else {})}
            tags = self.controller.tags
            known = {**json.loads(tags.get("codevisual.input") or "{}"), **json.loads(describe.arguments(data) or "{}")}
            tags["codevisual.input"] = json.dumps(known, ensure_ascii=False) if known else None
        except Exception:
            pass

    def _find_controller(self):
        """A ready-made view of a library, or data that was refused before the function could run, still has an owner."""
        if self.controller or self.endpoint is None:
            return
        owner = _view_class(self.endpoint) or next(iter(_functions_in(self.endpoint)), None)
        file = _file_of(owner)
        if not userfiles.is_user_file(file):
            return
        if isinstance(owner, type):
            verb = (self.method or "get").lower()
            function = Function(file, owner.__qualname__, self.actions.get(verb, verb), 0, True, 0)
        else:
            class_name, name = split_name(owner.__qualname__)
            function = Function(file, class_name, name, len(inspect.signature(owner).parameters), True, 0)
        span = Span(self.trace_id, self.root.id, f"{function.owner}.{function.name}", INTERNAL, _tags(function, "controller"))
        span.start, span.end = self.root.start, self.root.end
        for step in self.spans:
            if step.parent_id == self.root.id:
                step.parent_id = span.id
        if self.result is not None:
            span.tags["codevisual.output"] = describe.answer(self.result, function.hide)
        self.spans.append(span)
        self.controller = span


class Work(Request):
    """What a function does after the page already has its answer, such as sending an email."""

    def __init__(self, function, started_by):
        super().__init__()
        self.function, self.started_by = function, started_by
        self.spans = []
        self.answered = True

    def close(self):
        if self.closed:
            return
        self.closed = True
        for span in self.spans:
            span.tags.update({
                "codevisual.worker": self.function.owner,
                "codevisual.worker_function": self.function.name,
                "codevisual.worker_step": self.root.id.hex(),
                "codevisual.worker_started_by": self.started_by.hex(),
                "codevisual.worker_file": self.function.file,
            })
        _send(self)


def after(request):
    """For work that a request starts but does not wait for, such as a thread. Every function in it is work of its own."""
    later = Request()
    later.trace_id = request.started_by if isinstance(request, Work) else request.trace_id
    later.answered = later.closed = True
    return later


class _Nothing:
    """Stands in when nothing is recorded."""

    __slots__ = ()

    def __enter__(self):
        return self

    def __exit__(self, *error):
        return False

    def done(self, value):
        return value


NOTHING = _Nothing()


class Running:
    """One of the user's functions while it runs."""

    __slots__ = ("_request", "_span", "_function", "_before", "_token", "_result", "_has_result", "_owns_request")

    def __init__(self, function, values):
        request, parent = _here.get()
        self._owns_request = request.closed or request.answered and not isinstance(request, Work)
        if self._owns_request:
            # The page has its answer, so this is work of its own.
            started_by = request.started_by if isinstance(request, Work) else request.trace_id
            request = Work(function, started_by)
            parent = request.root

        is_controller = not isinstance(request, Work) and request.controller is None and _is_controller(function, request)
        span = Span(request.trace_id, (request.root if is_controller else parent).id, f"{function.owner}.{function.name}", INTERNAL,
                    _tags(function, "controller" if is_controller else "service"))
        span.function = function
        span.tags["codevisual.input"] = describe.arguments(values, function.hide)
        if is_controller:
            request.controller = span
        request.spans.append(span)
        self._request, self._span, self._function = request, span, function
        self._result, self._has_result = None, False
        self._token = _here.set((request, span))

    def __enter__(self):
        return self

    def done(self, value):
        self._result, self._has_result = value, True
        return value

    def __exit__(self, kind, error, trace):
        try:
            self._end(error)
        except Exception:
            pass
        return False

    def _end(self, error):
        try:
            _here.reset(self._token)
        except ValueError:
            pass  # It ended somewhere else than it started.
        span = self._span
        if self._request.closed:
            return
        span.end = time.time_ns()
        if error is not None:
            if isinstance(error, Exception):
                span.fail(reason_of(error))
        elif self._has_result:
            write = describe.answer if span is self._request.controller else describe.output
            span.tags["codevisual.output"] = write(self._result, self._function.hide)
        if self._owns_request:
            self._request.close()


def begin(function, values):
    """Called at the start of every function of the user. Must never stop it."""
    here = _here.get()
    if here is None or (len(here[0].spans) >= _MAX_STEPS and not here[0].answered):
        return NOTHING
    try:
        return Running(function, values)
    except Exception:
        return NOTHING


def request():
    """The request that is running now, or None."""
    here = _here.get()
    return here[0] if here else None


def enter(new_request):
    return _here.set((new_request, new_request.root))


def leave(token):
    try:
        _here.reset(token)
    except ValueError:
        pass


class Call:
    """A call to a database or to another program."""

    __slots__ = ("_span",)

    def __init__(self, name, tags):
        self._span = None
        here = _here.get()
        # After the answer only work with its own function is followed.
        if here is None or here[0].answered and not isinstance(here[0], Work) or here[0].closed or len(here[0].spans) >= _MAX_STEPS:
            return
        self._span = Span(here[0].trace_id, here[1].id, name, CLIENT, tags)
        here[0].spans.append(self._span)

    def tag(self, name, value):
        if self._span:
            self._span.tags[name] = value

    def end(self, error=None):
        if self._span and self._span.end is None:
            self._span.end = time.time_ns()
            if error is not None:
                self._span.fail(reason_of(error))

    def __enter__(self):
        return self

    def __exit__(self, kind, error, trace):
        self.end(error)
        return False


def log(severity, text):
    here = _here.get()
    if here and not here[0].closed and len(here[0].logs) < 1000:
        here[0].logs.append(Log(severity, mask.text(text), here[0].trace_id, here[1].id))


def reason_of(error):
    """"OutOfStock: Only 2 left". An error that carries a text for people, such as a 404, gives that text."""
    for name in ("detail", "description"):
        told = getattr(error, name, None)
        if isinstance(told, str) and told:
            return told
    name, said = type(error).__name__, str(error)
    return f"{name}: {said}" if said else name


def split_name(qualified):
    """"Orders.save" becomes ("Orders", "save"). Functions inside a function lose the name of the outer one."""
    parts = qualified.split(".")
    parts = [part for i, part in enumerate(parts) if part != "<locals>" and parts[i + 1:i + 2] != ["<locals>"]]
    return ".".join(parts[:-1]), parts[-1]


def _tags(function, kind):
    return {
        "codevisual.kind": kind, "codevisual.class": function.owner, "codevisual.function": function.name,
        "codevisual.parameter_count": function.parameters, "codevisual.file": function.file,
    }


def _is_controller(function, request):
    if function.is_route:
        return True
    if request.endpoint is None:
        return False
    owner = _view_class(request.endpoint)
    if owner is not None:
        names = _WEB_VERBS | set(request.actions.values())
        class_name = function.owner.partition(":")[2]
        return function.name in names and any(class_name == c.__qualname__ and function.file == _file_of(c) for c in owner.__mro__)
    return any(f.__code__.co_filename == function.file and split_name(f.__qualname__)[1] == function.name for f in _functions_in(request.endpoint))


def _view_class(endpoint):
    if isinstance(endpoint, type):
        return endpoint
    # Django and Flask, and then Django REST framework.
    owner = getattr(endpoint, "view_class", None) or getattr(endpoint, "cls", None)
    return owner if isinstance(owner, type) and owner.__name__ != "WrappedAPIView" else None


def _functions_in(endpoint, depth=0):
    """The user's own function behind the endpoint. Decorators often put other functions around it."""
    if depth > 6 or endpoint is None:
        return
    inner = [getattr(endpoint, "__wrapped__", None), getattr(endpoint, "func", None), getattr(endpoint, "__func__", None)]
    for cell in getattr(endpoint, "__closure__", None) or ():
        try:
            inner.append(cell.cell_contents)
        except ValueError:
            pass
    for found in inner:
        if callable(found):
            yield from _functions_in(found, depth + 1)
    if hasattr(endpoint, "__code__") and userfiles.is_user_file(endpoint.__code__.co_filename):
        yield endpoint


def _file_of(owner):
    if isinstance(owner, type):
        return os.path.abspath(getattr(sys.modules.get(owner.__module__), "__file__", None) or "") or None
    return owner.__code__.co_filename if owner is not None else None


def _route(path, values):
    """"/orders/7" with the value order_id=7 becomes "/orders/{order_id}"."""
    parts = path.split("/")
    for name, value in values.items():
        if str(value) in parts:
            parts[parts.index(str(value))] = "{" + str(name) + "}"
    return "/".join(parts)


def _send(request):
    now = time.time_ns()
    for span in request.spans:
        if span.end is None:
            span.end = now
    send.add(request.spans, request.logs)
