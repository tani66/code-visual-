"""A Flask app made by a function, with sqlite3 and a blueprint."""

from flask import Flask


def create_app():
    app = Flask(__name__)

    from . import orders
    app.register_blueprint(orders.blueprint)

    @app.route("/hello/<name>")
    def hello(name):
        return {"text": f"Hello {name}"}

    return app
