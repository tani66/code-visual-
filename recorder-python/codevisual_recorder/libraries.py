"""Records calls to databases and to other programs, logs, and work that goes on in a thread."""

import functools
import re
import threading
from contextvars import ContextVar, copy_context

from . import mask, steps, userfiles

_in_database = ContextVar("codevisual_in_database", default=False)
_WORK = re.compile(r"\s*(?:SELECT|INSERT|UPDATE|DELETE|WITH|MERGE|REPLACE|EXEC|EXECUTE|CALL)\b", re.I)
# Questions that a library asks the database for itself.
_OWN_QUESTIONS = re.compile(r"pg_catalog|sqlite_master|information_schema|sys\.fn_|@@|SELECT CAST\('test", re.I)


def _database(system, sql):
    """A step for one database command. Null if it is part of another one, or only the library talking to the database."""
    if isinstance(sql, bytes):
        sql = sql.decode("utf-8", "replace")
    sql = str(sql)
    if _in_database.get() or steps.request() is None or not _WORK.match(sql) or _OWN_QUESTIONS.search(sql):
        return steps.NOTHING
    return _Database(system, sql)


class _Database(steps.Call):
    __slots__ = ("_token",)

    def __init__(self, system, sql):
        super().__init__(system, {"db.system.name": system, "db.query.text": mask.text(sql)[:4000]})
        self._token = _in_database.set(True)

    def end(self, error=None):
        super().end(error)
        try:
            _in_database.reset(self._token)
        except (ValueError, RuntimeError):
            pass


def _wrap_execute(owner, name, system):
    original = getattr(owner, name, None)
    if original is None:
        return

    @functools.wraps(original)
    def execute(self, sql, *args, **kwargs):
        with _database(system, sql):
            return original(self, sql, *args, **kwargs)

    setattr(owner, name, execute)


def _wrap_async_execute(owner, name, system):
    original = getattr(owner, name, None)
    if original is None:
        return

    @functools.wraps(original)
    async def execute(self, sql, *args, **kwargs):
        with _database(system, sql):
            return await original(self, sql, *args, **kwargs)

    setattr(owner, name, execute)


def _sqlalchemy(module):
    from sqlalchemy import event

    @event.listens_for(module.Engine, "before_cursor_execute")
    def before(connection, cursor, statement, parameters, context, executemany):
        step = _database(connection.dialect.name, statement)
        if context is not None and step is not steps.NOTHING:
            context._codevisual = step

    @event.listens_for(module.Engine, "after_cursor_execute")
    def after(connection, cursor, statement, parameters, context, executemany):
        _end(context)

    @event.listens_for(module.Engine, "handle_error")
    def failed(error):
        _end(error.execution_context, error.original_exception)

    def _end(context, error=None):
        step = getattr(context, "_codevisual", None)
        if step is not None:
            step.end(error)


def _django(module):
    original = module.CursorWrapper._execute_with_wrappers

    @functools.wraps(original)
    def execute(self, sql, params, many, executor):
        system = {"microsoft": "mssql"}.get(self.db.vendor, self.db.vendor)
        with _database(system, sql):
            return original(self, sql, params, many, executor)

    module.CursorWrapper._execute_with_wrappers = execute


@functools.lru_cache(maxsize=None)
def _recorded_cursor(kind, system):
    """The same kind of cursor, but every command is a step. These cursors are written in C and cannot be changed."""
    class Recorded(kind):
        def execute(self, sql, *args, **kwargs):
            with _database(system, sql):
                return super().execute(sql, *args, **kwargs)

        def executemany(self, sql, *args, **kwargs):
            with _database(system, sql):
                return super().executemany(sql, *args, **kwargs)

    Recorded.__name__, Recorded.__qualname__, Recorded.__module__ = kind.__name__, kind.__qualname__, kind.__module__
    return Recorded


def _sqlite(module):
    original = module.connect

    class Connection(module.Connection):
        def cursor(self, factory=module.Cursor):
            return super().cursor(_recorded_cursor(factory, "sqlite") if isinstance(factory, type) else factory)

        def execute(self, sql, *args):
            return self.cursor().execute(sql, *args)

        def executemany(self, sql, *args):
            return self.cursor().executemany(sql, *args)

    @functools.wraps(original)
    def connect(*args, **kwargs):
        if len(args) < 6:
            kwargs.setdefault("factory", Connection)
        return original(*args, **kwargs)

    module.connect = connect


def _aiosqlite(module):
    original = module.Connection._execute

    @functools.wraps(original)
    async def execute(self, call, *args, **kwargs):
        if args and isinstance(args[0], str) and getattr(call, "__name__", "") in ("execute", "executemany", "_execute_insert", "_execute_fetchall"):
            with _database("sqlite", args[0]):
                return await original(self, call, *args, **kwargs)
        return await original(self, call, *args, **kwargs)

    module.Connection._execute = execute


def _psycopg2(module):
    original = module.connect
    from psycopg2.extensions import connection, cursor as plain

    class Connection(connection):
        def cursor(self, *args, **kwargs):
            if len(args) < 2:
                kind = kwargs.get("cursor_factory") or self.cursor_factory or plain
                kwargs["cursor_factory"] = _recorded_cursor(kind, "postgresql") if isinstance(kind, type) else kind
            return super().cursor(*args, **kwargs)

    @functools.wraps(original)
    def connect(dsn=None, connection_factory=None, cursor_factory=None, **kwargs):
        return original(dsn, connection_factory or Connection, cursor_factory, **kwargs)

    module.connect = connect


def _psycopg(module):
    for name in ("execute", "executemany"):
        _wrap_execute(module.Cursor, name, "postgresql")
        _wrap_async_execute(module.AsyncCursor, name, "postgresql")


def _asyncpg(module):
    for name in ("execute", "executemany", "fetch", "fetchrow", "fetchval"):
        _wrap_async_execute(module.Connection, name, "postgresql")


def _cursor_class(name, system):
    def patch(module):
        for function in ("execute", "executemany"):
            _wrap_execute(getattr(module, name), function, system)
    return patch


def _outside(method, url):
    """A step for a call to another program. The part after ? may hold a secret, so it is left out."""
    return steps.Call(f"{method}", {"http.request.method": str(method).upper(), "url.full": mask.text(str(url).split("?")[0])})


def _requests(module):
    original = module.Session.send

    @functools.wraps(original)
    def send(self, request, **kwargs):
        with _outside(request.method, request.url) as step:
            response = original(self, request, **kwargs)
            step.tag("http.response.status_code", response.status_code)
            return response

    module.Session.send = send


def _httpx(module):
    original, original_async = module.Client.send, module.AsyncClient.send

    @functools.wraps(original)
    def send(self, request, **kwargs):
        with _outside(request.method, request.url) as step:
            response = original(self, request, **kwargs)
            step.tag("http.response.status_code", response.status_code)
            return response

    @functools.wraps(original_async)
    async def send_async(self, request, **kwargs):
        with _outside(request.method, request.url) as step:
            response = await original_async(self, request, **kwargs)
            step.tag("http.response.status_code", response.status_code)
            return response

    module.Client.send, module.AsyncClient.send = send, send_async


def _aiohttp(module):
    original = module.ClientSession._request

    @functools.wraps(original)
    async def request(self, method, url, **kwargs):
        with _outside(method, url) as step:
            response = await original(self, method, url, **kwargs)
            step.tag("http.response.status_code", response.status)
            return response

    module.ClientSession._request = request


def _urllib(module):
    original = module.OpenerDirector.open

    @functools.wraps(original)
    def open(self, address, *args, **kwargs):
        url = address if isinstance(address, str) else address.full_url
        if not url.lower().startswith("http"):
            return original(self, address, *args, **kwargs)
        has_data = bool(args and args[0]) or kwargs.get("data") is not None
        method = ("POST" if has_data else "GET") if isinstance(address, str) else address.get_method()
        with _outside(method, url) as step:
            try:
                response = original(self, address, *args, **kwargs)
            except module.HTTPError as error:
                step.tag("http.response.status_code", error.code)
                raise
            step.tag("http.response.status_code", getattr(response, "status", None))
            return response

    module.OpenerDirector.open = open


def _botocore(module):
    """The library for Amazon's servers."""
    original = module.URLLib3Session.send

    @functools.wraps(original)
    def send(self, request):
        with _outside(request.method, request.url) as step:
            response = original(self, request)
            step.tag("http.response.status_code", response.status_code)
            return response

    module.URLLib3Session.send = send


def _logging(module):
    original = module.Logger.callHandlers

    @functools.wraps(original)
    def call_handlers(self, record):
        try:
            # Only the user's own logs, not those of libraries.
            if record.levelno >= module.INFO and steps.request() and userfiles.is_user_file(record.pathname):
                text = record.getMessage()
                if record.exc_info and record.exc_info[1]:
                    text += f" ({steps.reason_of(record.exc_info[1])})"
                steps.log(17 if record.levelno >= module.ERROR else 13 if record.levelno >= module.WARNING else 9, text)
        except Exception:
            pass
        return original(self, record)

    module.Logger.callHandlers = call_handlers


def _threading(module):
    original = module.Thread.start

    @functools.wraps(original)
    def start(self):
        try:
            _follow(self)
        except Exception:
            pass
        return original(self)

    module.Thread.start = start


def _follow(thread):
    """A thread that a click started runs next to it or after it. Its steps become background work of that click."""
    request = steps.request()
    if request is None or isinstance(thread, threading.Timer):
        return
    target = getattr(thread, "_target", None)
    code = getattr(getattr(target, "__func__", target), "__code__", None) or type(thread).run.__code__
    if not userfiles.is_user_file(code.co_filename):
        return
    run = thread.run

    def run_as_work():
        token = steps.enter(steps.after(request))
        try:
            run()
        finally:
            steps.leave(token)

    thread.run = run_as_work


def _thread_pool(module):
    original = module.ThreadPoolExecutor.submit

    @functools.wraps(original)
    def submit(self, function, /, *args, **kwargs):
        if steps.request() is None:
            return original(self, function, *args, **kwargs)
        return original(self, copy_context().run, function, *args, **kwargs)

    module.ThreadPoolExecutor.submit = submit


PATCHES = {
    "sqlalchemy": lambda module: _sqlalchemy(module.engine),
    "django.db.backends.utils": _django,
    "sqlite3": _sqlite,
    "aiosqlite.core": _aiosqlite,
    "psycopg2": _psycopg2,
    "psycopg": _psycopg,
    "asyncpg.connection": _asyncpg,
    "pymysql.cursors": _cursor_class("Cursor", "mysql"),
    "MySQLdb.cursors": _cursor_class("BaseCursor", "mysql"),
    "mysql.connector.cursor": _cursor_class("MySQLCursor", "mysql"),
    "mysql.connector.cursor_cext": _cursor_class("CMySQLCursor", "mysql"),
    "requests.sessions": _requests,
    "httpx": _httpx,
    "aiohttp.client": _aiohttp,
    "urllib.request": _urllib,
    "botocore.httpsession": _botocore,
    "logging": _logging,
    "threading": _threading,
    "concurrent.futures.thread": _thread_pool,
}
