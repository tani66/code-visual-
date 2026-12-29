import functools
import sqlite3
import threading

from flask import Blueprint, abort, jsonify, request
from flask.views import MethodView

blueprint = Blueprint("orders", __name__)
connection = sqlite3.connect(":memory:", check_same_thread=False)
connection.execute("CREATE TABLE orders (id INTEGER PRIMARY KEY, item TEXT)")


def log_in_first(view):
    @functools.wraps(view)
    def wrapper(*args, **kwargs):
        if request.args.get("user") is None:
            abort(401, "Log in first")
        return view(*args, **kwargs)
    return wrapper


@blueprint.post("/orders")
@log_in_first
def add_order():
    order = Orders().save(request.get_json()["item"])
    threading.Thread(target=tell_the_kitchen, args=(order["id"],)).start()
    return jsonify(order), 201


@blueprint.get("/orders/<int:order_id>")
def show_order(order_id):
    order = Orders().find(order_id)
    if order is None:
        return {"message": "Not here"}, 404
    return order


@blueprint.post("/login")
def login():
    return {"ok": check_password(request.form["name"], request.form["password"])}


def check_password(name, plain):
    return plain == "hunter2"


class Orders:
    def save(self, item):
        with connection:
            cursor = connection.execute("INSERT INTO orders (item) VALUES (?)", (item,))
        return {"id": cursor.lastrowid, "item": item}

    def find(self, order_id):
        row = connection.cursor().execute("SELECT id, item FROM orders WHERE id = ?", (order_id,)).fetchone()
        return row and {"id": row[0], "item": row[1]}


def tell_the_kitchen(order_id):
    count = connection.execute("SELECT count(*) FROM orders").fetchone()[0]
    return note(count)


def note(count):
    return f"{count} orders"


class Report(MethodView):
    def get(self):
        raise ValueError("The report is broken")


blueprint.add_url_rule("/report", view_func=Report.as_view("report"))
