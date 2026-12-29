"""Sends steps and logs to the Connector on this computer, on its own thread, so the app never waits.

The format is the standard one of OpenTelemetry (OTLP over HTTP, protobuf). It is written by hand here,
so nothing has to be installed and nothing can clash with the packages of the app.
"""

import atexit
import http.client
import json
import queue
import struct
import threading

HOST, PORT = "127.0.0.1", 5100
_SOURCE = "CodeVisual.Recorder"
_HEARTBEAT_SECONDS = 3

_waiting = queue.Queue(maxsize=500)
_app_name = "Python app"


def start(name, folder):
    global _app_name
    _app_name = name
    threading.Thread(target=_send_all, name="codevisual-send", daemon=True).start()
    threading.Thread(target=_heartbeat, args=(name, folder), name="codevisual-heartbeat", daemon=True).start()
    atexit.register(_finish)


def add(spans, logs):
    """If the Connector does not answer, old steps are not worth keeping."""
    try:
        _waiting.put_nowait((spans, logs))
    except queue.Full:
        pass


def _send_all():
    while True:
        item = _waiting.get()
        try:
            if item is not None:
                spans, logs = item
                if logs:
                    _post("/v1/logs", _resource(logs_message(logs)), "application/x-protobuf")
                _post("/v1/traces", _resource(spans_message(spans)), "application/x-protobuf")
        except Exception:
            pass  # The Connector is not running, or a step could not be written.
        finally:
            _waiting.task_done()


def _heartbeat(name, folder):
    message = json.dumps({"app": name, "folder": folder}).encode()
    pause = threading.Event()
    while True:
        try:
            _post("/api/heartbeat", message, "application/json")
        except Exception:
            pass
        pause.wait(_HEARTBEAT_SECONDS)


def _finish():
    """A last moment for the steps that are still waiting."""
    done = threading.Event()
    threading.Thread(target=lambda: (_waiting.join(), done.set()), daemon=True).start()
    done.wait(1)


def _post(path, body, kind):
    connection = http.client.HTTPConnection(HOST, PORT, timeout=2)
    try:
        connection.request("POST", path, body, {"Content-Type": kind})
        connection.getresponse().read()
    finally:
        connection.close()


# From here on: the protobuf format. A message is a row of fields, and every field starts with its number.


def _number(value):
    value &= (1 << 64) - 1
    parts = bytearray()
    while value > 127:
        parts.append(value & 127 | 128)
        value >>= 7
    parts.append(value)
    return bytes(parts)


def _part(field, data):
    data = data.encode("utf-8", "replace") if isinstance(data, str) else data
    return _number(field << 3 | 2) + _number(len(data)) + data


def _whole(field, value):
    return _number(field << 3) + _number(value)


def _time(field, nanoseconds):
    return _number(field << 3 | 1) + struct.pack("<Q", nanoseconds)


def _tag(field, name, value):
    if isinstance(value, bool):
        data = _whole(2, int(value))
    elif isinstance(value, int):
        data = _whole(3, value)
    else:
        data = _part(1, str(value))
    return _part(field, _part(1, name) + _part(2, data))


def _resource(items):
    """Every message says first which app it comes from."""
    return _part(1, _part(1, _tag(1, "service.name", _app_name)) + _part(2, _part(1, _part(1, _SOURCE)) + items))


def spans_message(spans):
    return b"".join(_part(2, _span(span)) for span in spans)


def _span(span):
    data = _part(1, span.trace_id) + _part(2, span.id)
    if span.parent_id:
        data += _part(4, span.parent_id)
    data += _part(5, span.name) + _whole(6, span.kind) + _time(7, span.start) + _time(8, span.end)
    data += b"".join(_tag(9, name, value) for name, value in span.tags.items() if value is not None)
    if span.failed:
        data += _part(15, _part(2, span.reason or "") + _whole(3, 2))
    return data


def logs_message(logs):
    return b"".join(_part(2, _log(log)) for log in logs)


def _log(log):
    data = _time(1, log.time) + _whole(2, log.severity) + _part(5, _part(1, log.text)) + _part(9, log.trace_id)
    return data + (_part(10, log.span_id) if log.span_id else b"")
