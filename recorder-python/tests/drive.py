"""Starts one of the test apps with the Recorder, sends it some messages, and prints the steps as JSON.

Every app runs in its own Python, because the Recorder changes libraries in memory.
"""

import json
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(HERE))

from codevisual_recorder import patches, rewrite, send, userfiles  # noqa: E402

sent = []
send.add = lambda spans, logs: sent.append((spans, logs))


def record(folder):
    folder = os.path.abspath(folder)
    userfiles.set_folders(folder, folder)
    rewrite.install()
    patches.install()
    os.chdir(folder)
    sys.path.insert(0, folder)


def fastapi():
    record(os.path.join(HERE, "..", "..", "samples", "python-demo"))
    from fastapi.testclient import TestClient
    import main
    with TestClient(main.app, raise_server_exceptions=False) as client:
        yield client.post("/api/orders", json={"item": "Pen", "quantity": 2})
        yield client.get("/api/orders")
        yield client.post("/api/orders/99/pay")
        yield client.post("/api/orders", json={"item": "Pen", "quantity": 0})
        yield client.get("/")
        yield client.get("/logo.png")


def flask():
    record(os.path.join(HERE, "apps"))
    from flask_shop import create_app
    client = create_app().test_client()
    yield client.post("/orders", json={"item": "Tea"})
    yield client.post("/orders?user=ann", json={"item": "Tea"})
    yield client.get("/orders/1")
    yield client.get("/orders/5")
    yield client.get("/hello/ann")
    yield client.post("/login", data={"name": "ann", "password": "hunter2"})
    yield client.get("/report")
    yield client.get("/nothing")


def django():
    record(os.path.join(HERE, "apps", "django_shop"))
    os.environ["DJANGO_SETTINGS_MODULE"] = "config"
    import django
    django.setup()
    from django.db import connection
    from django.test import Client
    from shop.models import Order
    with connection.schema_editor() as editor:
        editor.create_model(Order)
    # The client of Django does not go through the door of a real server, so this one does.
    from django.core.handlers.wsgi import WSGIHandler
    from werkzeug.test import Client as Browser
    del Client
    client = Browser(WSGIHandler())
    yield client.post("/orders/add", json={"item": "Tea"})
    yield client.get("/orders/1")
    yield client.get("/orders/9")
    yield client.get("/rest/")
    yield client.post("/rest/", json={"item": "Milk", "quantity": 2})
    yield client.post("/count", json={"item": "Milk"})


answers = [response.status_code for response in globals()[sys.argv[1]]()]
time.sleep(0.6)
print(json.dumps({"answers": answers, "requests": [
    {"steps": [{"name": s.name, "id": s.id.hex(), "parent": s.parent_id.hex() if s.parent_id else None, "failed": s.failed, "reason": s.reason, "tags": s.tags} for s in spans],
     "logs": [log.text for log in logs]}
    for spans, logs in sent]}))
