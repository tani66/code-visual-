"""Writes a function's input and output as short JSON, with secrets masked.

Only values that are already in memory are read. Properties are never called and queries are never run,
because that could start work or ask the database again.
"""

import datetime
import decimal
import enum
import json
import math
import pathlib
import uuid

from . import mask, userfiles

_MAX_DEPTH = 4
_MAX_ITEMS = 5
_MAX_TEXT = 200
_MAX_BODY = 200_000

_PLAIN = (datetime.date, datetime.time, datetime.timedelta, decimal.Decimal, uuid.UUID, pathlib.PurePath)


class _Unknown(str):
    """A thing that says nothing about the data, such as a database connection. Only its kind is written."""


def arguments(values, hide_all=False):
    """The input of a function. Tools it is given, such as a database connection, are left out."""
    data = {}
    for name, value in values.items():
        described = _named(name, value, 0)
        if not _says_nothing(described):
            data[name] = described
    return _write(data, hide_all) if data else None


def output(value, hide_all=False):
    return _write(_describe(value, 0), hide_all)


def answer(value, hide_all=False):
    """What a view gives back. Frameworks wrap it in a response, so the data is taken out of it."""
    if isinstance(value, tuple) and value and not hasattr(value, "_fields"):
        value = value[0]  # Flask: return data, 404
    package = type(value).__module__.split(".")[0]
    if package not in ("flask", "werkzeug", "django", "rest_framework", "starlette", "fastapi", "quart"):
        return output(value, hide_all)
    fields = getattr(value, "__dict__", {})
    if "data" in fields and package == "rest_framework":
        return output(fields["data"], hide_all)
    body = _body(value, fields)
    if body is None:
        return None
    kind = str(getattr(value, "headers", {}).get("content-type", ""))
    if "json" in kind and len(body) <= _MAX_BODY:
        try:
            return output(json.loads(body), hide_all)
        except ValueError:
            return None
    return json.dumps("(a page)") if "html" in kind else None


def _body(value, fields):
    """The bytes of a response that is complete. A response that is still being made is not touched."""
    if isinstance(fields.get("body"), bytes):  # Starlette and FastAPI
        return fields["body"]
    if isinstance(fields.get("_container"), list):  # Django
        return b"".join(part for part in fields["_container"] if isinstance(part, bytes))
    if isinstance(fields.get("response"), list):  # Flask
        return b"".join(part if isinstance(part, bytes) else str(part).encode() for part in fields["response"])
    return None


def _write(data, hide_all):
    return json.dumps(mask.everything(data) if hide_all else data, ensure_ascii=False)


def _says_nothing(data):
    if isinstance(data, dict):
        return bool(data) and all(_says_nothing(value) for value in data.values())
    return isinstance(data, _Unknown)


def _named(name, value, depth):
    return mask.HIDDEN if value is not None and mask.is_secret_name(name) else _describe(value, depth)


def _describe(value, depth):
    if value is None or isinstance(value, bool):
        return value
    if isinstance(value, enum.Enum):
        return _describe(value.value, depth)
    if isinstance(value, str):
        return _shorten(mask.text(str(value)))
    if isinstance(value, int):
        return int(value)
    if isinstance(value, float):
        return float(value) if math.isfinite(value) else str(value)
    if isinstance(value, _PLAIN):
        return _shorten(mask.text(str(value)))
    if isinstance(value, (bytes, bytearray, memoryview)):
        return f"({len(value)} bytes)"

    kind = type(value)
    if depth >= _MAX_DEPTH:
        return _Unknown(f"({kind.__name__})")
    if isinstance(value, dict):
        return _fields(list(value.items()), depth)
    if isinstance(value, tuple) and hasattr(value, "_fields"):
        return _fields(list(zip(value._fields, value)), depth)
    if isinstance(value, (list, tuple, set, frozenset)):
        items = [_describe(item, depth + 1) for item in list(value)[:_MAX_ITEMS]]
        return items + [f"... {len(value)} in total"] if len(value) > _MAX_ITEMS else items

    if kind.__name__ == "UploadFile" or kind.__name__ == "FileStorage" or kind.__name__.endswith("UploadedFile"):
        name = getattr(value, "filename", None) or getattr(value, "name", None)
        return f"(file {_shorten(str(name))})"
    if not userfiles.is_user_class(kind):
        return _Unknown(f"({kind.__name__})")

    # Only what the object holds right now. This never loads more from the database.
    held = dict(getattr(value, "__dict__", None) or {})
    for name in getattr(kind, "__slots__", ()):
        if isinstance(name, str) and hasattr(kind, name) and not name.startswith("_"):
            try:
                held[name] = object.__getattribute__(value, name)
            except AttributeError:
                pass
    fields = [(name, item) for name, item in held.items() if not str(name).startswith("_") and not callable(item)]
    return _fields(fields, depth, len(fields)) if fields else _Unknown(f"({kind.__name__})")


def _fields(items, depth, most=_MAX_ITEMS * 4):
    data = {str(name): _named(name, value, depth + 1) for name, value in items[:most]}
    if len(items) > most:
        data["..."] = f"{len(items)} in total"
    return data


def _shorten(value):
    return value if len(value) <= _MAX_TEXT else value[:_MAX_TEXT] + "..."
