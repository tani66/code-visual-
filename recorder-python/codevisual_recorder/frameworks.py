"""Finds out when a message from the browser starts and ends, in FastAPI, Starlette, Flask and Django."""

import functools
import json

from . import steps


def _starlette(module):
    """FastAPI is built on this too."""
    _wrap_asgi(module.Starlette, lambda: True)


def _fastapi_errors(module):
    original = module.RequestValidationError.__init__

    @functools.wraps(original)
    def init(self, errors, *args, **kwargs):
        original(self, errors, *args, **kwargs)
        _remember_wrong_data(errors)

    module.RequestValidationError.__init__ = init


def _remember_wrong_data(errors):
    """Which field was wrong and why. The value itself is not written."""
    try:
        request = steps.request()
        if request and not request.problem:
            # The first part only says "body" or "query".
            request.problem = "; ".join(
                f"{'.'.join(str(part) for part in e['loc'][1:]) or e['loc'][0]}: {e['msg']}" for e in list(errors)[:5])
    except Exception:
        pass


def _starlette_errors(module):
    """An error such as "Not authenticated" can come from a library, before the user's function runs."""
    original = module.HTTPException.__init__

    @functools.wraps(original)
    def init(self, *args, **kwargs):
        original(self, *args, **kwargs)
        _remember(self)

    module.HTTPException.__init__ = init


def _remember(error):
    request = steps.request()
    if request:
        request.problem = steps.reason_of(error)


def _wrap_asgi(owner, is_on):
    original = owner.__call__

    @functools.wraps(original)
    async def call(self, scope, receive, send):
        if scope.get("type") != "http" or steps.request() or not is_on():
            return await original(self, scope, receive, send)

        request = steps.Request(scope["method"], scope["path"])
        status = 500

        async def watch(message):
            nonlocal status
            if message["type"] == "http.response.start":
                status = message["status"]
            await send(message)
            if message["type"] == "http.response.body" and not message.get("more_body"):
                request.answer(status)
                if status < 500:  # An error is raised once more after its answer. It tells the reason.
                    _finish_asgi(request, scope)

        token = steps.enter(request)
        try:
            return await original(self, scope, receive, watch)
        except Exception as error:
            request.root.fail(steps.reason_of(error))
            raise
        finally:
            steps.leave(token)
            request.answer(status)
            _finish_asgi(request, scope)

    owner.__call__ = call


def _finish_asgi(request, scope):
    try:
        request.endpoint = request.endpoint or scope.get("endpoint")
        request.path_values = request.path_values or dict(scope.get("path_params") or {})
        request.close()
    except Exception:
        pass


def _wrap_wsgi(owner, is_on):
    original = owner.__call__

    @functools.wraps(original)
    def call(self, environ, start_response):
        if steps.request() or not is_on():
            return original(self, environ, start_response)

        request = steps.Request(environ.get("REQUEST_METHOD", "GET"), environ.get("PATH_INFO") or "/")
        status = 500

        def watch(line, *args, **kwargs):
            nonlocal status
            status = int(line.split(" ")[0])
            return start_response(line, *args, **kwargs)

        token = steps.enter(request)
        try:
            return original(self, environ, watch)
        except Exception as error:
            request.root.fail(steps.reason_of(error))
            raise
        finally:
            steps.leave(token)
            request.answer(status)
            try:
                request.close()
            except Exception:
                pass

    owner.__call__ = call


def _flask(module):
    _wrap_wsgi(module.Flask, lambda: True)
    original = module.Flask.dispatch_request

    @functools.wraps(original)
    def dispatch_request(self, *args, **kwargs):
        request = steps.request()
        try:
            message = module.request._get_current_object()
            request.endpoint = self.view_functions.get(message.endpoint)
            request.path_values = dict(message.view_args or {})
            request.read_input = lambda: _flask_input(message)
        except Exception:
            pass
        try:
            return original(self, *args, **kwargs)
        except Exception as error:
            _remember(error)
            raise

    module.Flask.dispatch_request = dispatch_request


def _flask_input(message):
    """Only what the app itself has already read. Reading more could take it away from the app."""
    read = message.__dict__
    data = message.args.to_dict()
    sent = next((value for value in read.get("_cached_json", ()) if isinstance(value, (dict, list))), None)
    form = read.get("form")
    return data, sent if sent is not None else form.to_dict() if form else None


def _django_on():
    from django.conf import settings
    if settings.DEBUG:
        return True
    global _told
    if not _told:
        _told = True
        print("Code Visual is off, because DEBUG is not on in the settings of this app.", flush=True)
    return False


_told = False


def _django_wsgi(module):
    _wrap_wsgi(module.WSGIHandler, _django_on)


def _django_asgi(module):
    _wrap_asgi(module.ASGIHandler, _django_on)


def _django_base(module):
    original = module.BaseHandler.resolve_request

    @functools.wraps(original)
    def resolve_request(self, message):
        match = original(self, message)
        request = steps.request()
        if request:
            request.endpoint = match.func
            request.actions = dict(getattr(match.func, "actions", None) or {})
            request.path_values = dict(match.kwargs)
            request.read_input = lambda: _django_input(message, request)
        return match

    module.BaseHandler.resolve_request = resolve_request


def _django_input(message, request):
    read = message.__dict__
    data = message.GET.dict()
    body = getattr(request, "rest_data", None)
    if body is None and "_post" in read and read["_post"]:
        body = read["_post"].dict()
        body.pop("csrfmiddlewaretoken", None)
    if body is None and isinstance(read.get("_body"), bytes) and "json" in (message.content_type or ""):
        body = json.loads(read["_body"] or b"{}")
    return data, body


def _rest_framework(module):
    original = module.Request._load_data_and_files

    @functools.wraps(original)
    def load(self):
        original(self)
        request = steps.request()
        data = self.__dict__.get("_full_data")
        if request and data is not None:
            request.rest_data = data.dict() if hasattr(data, "dict") else data

    module.Request._load_data_and_files = load


def _rest_framework_views(module):
    handle, dispatch = module.APIView.handle_exception, module.APIView.dispatch

    @functools.wraps(handle)
    def handle_exception(self, error):
        _remember(error)
        return handle(self, error)

    @functools.wraps(dispatch)
    def dispatch_and_keep(self, message, *args, **kwargs):
        response = dispatch(self, message, *args, **kwargs)
        request = steps.request()
        if request:
            request.result = response
        return response

    module.APIView.handle_exception, module.APIView.dispatch = handle_exception, dispatch_and_keep


def _uvicorn(module):
    """The app runs in this one program. A second one, for restarts, would not have the Recorder."""
    original = module.run

    @functools.wraps(original)
    def run(*args, **kwargs):
        kwargs["reload"] = False
        kwargs["workers"] = None
        return original(*args, **kwargs)

    module.run = run


def _werkzeug(module):
    original = module.run_simple

    @functools.wraps(original)
    def run_simple(*args, **kwargs):
        kwargs["use_reloader"] = False
        return original(*args, **kwargs)

    module.run_simple = run_simple


PATCHES = {
    "starlette.applications": _starlette,
    "starlette.exceptions": _starlette_errors,
    "fastapi.exceptions": _fastapi_errors,
    "flask.app": _flask,
    "django.core.handlers.wsgi": _django_wsgi,
    "django.core.handlers.asgi": _django_asgi,
    "django.core.handlers.base": _django_base,
    "rest_framework.request": _rest_framework,
    "rest_framework.views": _rest_framework_views,
    "uvicorn.main": _uvicorn,
    "werkzeug.serving": _werkzeug,
}
