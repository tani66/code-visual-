"""Run with: python -m unittest discover recorder-python/tests

The tests of an app are skipped if its framework is not installed in this Python.
"""

import ast
import importlib.util
import json
import os
import re
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(HERE))

import find_app  # noqa: E402
from codevisual_recorder import describe, mask, rewrite, steps, userfiles  # noqa: E402


def drive(app):
    result = subprocess.run([sys.executable, os.path.join(HERE, "drive.py"), app], capture_output=True, text=True, timeout=60)
    if result.returncode:
        raise AssertionError(result.stderr)
    return json.loads(result.stdout.splitlines()[-1])


def tree(request):
    """The steps as short lines, with two spaces for every step they are inside."""
    ids = {step["id"] for step in request["steps"]}
    lines = []

    def add(parent, depth):
        for step in request["steps"]:
            if (step["parent"] if step["parent"] in ids else None) == parent:
                tags = step["tags"]
                sql = " ".join((tags.get("db.query.text") or "").split()[:1])
                kind = tags.get("codevisual.kind") or ("database" if sql else "message")
                lines.append("  " * depth + f"{kind} {sql or step['name']}" + (f" ! {step['reason']}" if step["failed"] else ""))
                add(step["id"], depth + 1)

    add(None, 0)
    return lines


class AppTests:
    """The same for every framework."""

    @classmethod
    def setUpClass(cls):
        if importlib.util.find_spec(cls.needs) is None:
            raise unittest.SkipTest(f"{cls.needs} is not installed")
        cls.result = drive(cls.app)
        cls.requests = cls.result["requests"]
        cls.trees = [tree(request) for request in cls.requests]

    def step(self, name, number=0):
        return [s for r in self.requests for s in r["steps"] if s["name"].endswith(name)][number]


class FastApiTests(AppTests, unittest.TestCase):
    app = needs = "fastapi"

    def test_the_app_answers_as_always(self):
        self.assertEqual([201, 200, 404, 422, 200, 404], self.result["answers"])

    def test_follows_a_click_down_to_the_database(self):
        self.assertEqual([
            "message POST /api/orders",
            "  controller shop/orders_api.py.create_order",
            "    service shop/order_service.py.create_order",
            "      database SELECT", "      database INSERT", "      database UPDATE"], self.trees[0])
        self.assertEqual({"new_order": {"item": "Pen", "quantity": 2}}, json.loads(self.step("orders_api.py.create_order")["tags"]["codevisual.input"]))
        self.assertEqual(["Order 1 was created"], self.requests[0]["logs"])

    def test_work_after_the_answer_is_separate_and_knows_its_click(self):
        self.assertEqual(["service shop/receipts.py.send_receipt", "  service shop/receipts.py.write_receipt"], self.trees[1])
        self.assertIn("codevisual.worker_started_by", self.requests[1]["steps"][0]["tags"])

    def test_tells_where_and_why_it_failed(self):
        self.assertEqual("      service shop/order_service.py.find_order ! This order does not exist.", self.trees[3][3])
        self.assertEqual("  controller shop/orders_api.py.create_order ! quantity: Input should be greater than 0", self.trees[4][1])
        self.assertEqual("/api/orders/{order_id}/pay", self.requests[3]["steps"][0]["tags"]["http.route"])

    def test_loading_the_page_is_not_shown(self):
        self.assertEqual(5, len(self.requests))


class FlaskTests(AppTests, unittest.TestCase):
    app = needs = "flask"

    def test_the_app_answers_as_always(self):
        self.assertEqual([401, 201, 200, 404, 200, 200, 500, 404], self.result["answers"])

    def test_follows_views_classes_and_sqlite(self):
        self.assertIn([
            "message GET /orders/1", "  controller flask_shop/orders.py.show_order",
            "    service flask_shop/orders.py:Orders.find", "      database SELECT"], self.trees)
        self.assertIn(["service flask_shop/orders.py.tell_the_kitchen", "  database SELECT", "  service flask_shop/orders.py.note"], self.trees)

    def test_a_view_that_was_never_reached_still_has_its_name(self):
        self.assertEqual("  controller flask_shop/orders.py.add_order ! Log in first", self.trees[0][1])

    def test_reads_what_the_browser_sent_without_passwords(self):
        self.assertEqual({"user": "ann", "item": "Tea"}, json.loads(self.step("add_order", 1)["tags"]["codevisual.input"]))
        self.assertEqual({"name": "ann", "password": "****"}, json.loads(self.step("orders.py.login")["tags"]["codevisual.input"]))
        self.assertNotIn("hunter2", json.dumps(self.requests))


class DjangoTests(AppTests, unittest.TestCase):
    app, needs = "django", "rest_framework"

    def test_the_app_answers_as_always(self):
        self.assertEqual([201, 200, 404, 200, 201, 200], self.result["answers"])

    def test_follows_views_models_and_the_database(self):
        self.assertEqual([
            "message POST /orders/add", "  controller shop/views.py.add_order", "    database INSERT",
            "    service shop/models.py:Order.reserve", "      database UPDATE"], self.trees[0])
        self.assertEqual("  controller shop/views.py:OrderView.get ! Http404: No Order matches the given query.", self.trees[2][1])

    def test_a_ready_made_view_has_the_name_of_the_users_class(self):
        self.assertEqual(["message POST /rest/", "  controller shop/views.py:OrderViewSet.create", "    database INSERT"], self.trees[4])
        tags = self.step("OrderViewSet.create")["tags"]
        self.assertEqual({"item": "Milk", "quantity": 2}, json.loads(tags["codevisual.input"]))
        self.assertEqual({"id": 2, "item": "Milk", "quantity": 2}, json.loads(tags["codevisual.output"]))


class RewriteTests(unittest.TestCase):
    CODE = '''
import functools

def deco(f):
    @functools.wraps(f)
    def inner(*a, **k):
        return f(*a, **k)
    return inner

class Shop:
    """A shop."""
    @staticmethod
    def add(a, b=2, *rest, c, **more):
        """Adds."""
        return a + b + c

    @property
    def size(self):
        return 1

    def _hidden(self):
        return 1

    def total(self, items):
        global last
        last = [self.add(i, c=0) for i in items]
        try:
            return sum(last)
        finally:
            self.done = True

    async def later(self):
        return lambda: (yield)

@deco
def boom(x):
    y = x + 1
    raise ValueError(y)

def many():
    for i in range(3):
        yield i
'''

    def setUp(self):
        self.folder = tempfile.TemporaryDirectory()
        self.path = os.path.join(self.folder.name, "shop.py")
        with open(self.path, "w") as file:
            file.write(self.CODE)
        userfiles.set_folders(self.folder.name, self.folder.name)
        rewrite._functions.clear()
        import builtins
        setattr(builtins, rewrite._STEP, rewrite._begin)
        self.shop = {"__name__": "shop"}
        exec(rewrite.read(self.path), self.shop)

    def tearDown(self):
        self.folder.cleanup()

    def test_follows_only_functions_that_say_something(self):
        names = [f"{f.owner}.{f.name}" for f in rewrite._functions]
        self.assertEqual(["shop.py.deco", "shop.py:Shop.add", "shop.py:Shop.total", "shop.py:Shop.later", "shop.py.boom"], names)
        self.assertEqual([5, 1, 0, 1], [f.parameters for f in rewrite._functions if f.name != "deco"])

    def test_the_code_does_the_same_as_before(self):
        shop = self.shop["Shop"]()
        request = steps.Request("GET", "/x")
        token = steps.enter(request)
        try:
            self.assertEqual(9, shop.total([1, 2]) + shop.size + shop._hidden())
            self.assertEqual([0, 1, 2], list(self.shop["many"]()))
            try:
                self.shop["boom"](4)
            except ValueError as error:
                frame = error.__traceback__
        finally:
            steps.leave(token)
        self.assertEqual("Adds.", shop.add.__doc__)
        while frame.tb_next:
            frame = frame.tb_next
        self.assertEqual(self.CODE.splitlines().index("    raise ValueError(y)") + 1, frame.tb_lineno)
        self.assertEqual(["total", "add", "add", "boom"], [s.function.name for s in request.spans[1:]])
        self.assertEqual("ValueError: 5", request.spans[-1].reason)

    def test_does_nothing_without_a_request(self):
        self.assertEqual(3, self.shop["Shop"]().add(1, c=0))
        self.assertIsNone(steps.request())

    def test_a_broken_recorder_does_not_break_the_app(self):
        original = steps.describe.arguments
        steps.describe.arguments = lambda *a: 1 / 0
        token = steps.enter(steps.Request("GET", "/x"))
        try:
            self.assertEqual(3, self.shop["Shop"]().add(1, c=0))
        finally:
            steps.leave(token)
            steps.describe.arguments = original


class DescribeTests(unittest.TestCase):
    def test_hides_secrets(self):
        self.assertEqual('{"password": "****", "note": "token=****"}', describe.output({"password": "a", "note": "token=abc"}))
        self.assertEqual('{"plain": "****", "ok": true}', describe.arguments({"plain": "a", "ok": True}, hide_all=True))
        self.assertEqual("postgresql://ann:****@db/shop", mask.text("postgresql://ann:hunter2@db/shop"))
        self.assertEqual("Bearer ****", mask.text("Bearer abcdefgh1234"))
        self.assertTrue(mask.works_with_secrets("app/passwords.py", "verify"))
        self.assertFalse(mask.works_with_secrets("app/orders.py", "save"))

    def test_long_data_is_cut_and_tools_are_left_out(self):
        self.assertEqual('[0, 1, 2, 3, 4, "... 9 in total"]', describe.output(list(range(9))))
        self.assertIsNone(describe.arguments({"db": object()}))
        self.assertEqual('{"id": 1}', describe.arguments({"db": object(), "id": 1}))

    def test_never_runs_code_of_an_object(self):
        class Order:
            def __init__(self):
                self.id, self._cache = 1, 2

            @property
            def lines(self):
                raise AssertionError("This would ask the database")
        with tempfile.TemporaryDirectory() as folder:
            userfiles.set_folders(HERE, HERE)
            self.assertEqual('{"id": 1}', describe.output(Order()))


class FindAppTests(unittest.TestCase):
    def look(self, files, path):
        with tempfile.TemporaryDirectory() as folder:
            for name, text in {"requirements.txt": "", **files}.items():
                full = os.path.join(folder, "proj", name)
                os.makedirs(os.path.dirname(full), exist_ok=True)
                with open(full, "w") as file:
                    file.write(text)
            found = find_app.look(os.path.join(folder, "proj", path))
            return found and (found["kind"], os.path.relpath(found["folder"], os.path.join(folder, "proj")), found["target"], found["port"])

    def test_finds_the_folder_that_the_imports_need(self):
        files = {"backend/app/main.py": "from fastapi import FastAPI\nfrom app.models import X\napp = FastAPI()\n", "backend/app/models.py": "X = 1"}
        self.assertEqual(("app", "backend", "app.main:app", 8000), self.look(files, "backend/app/main.py"))
        files = {"api/main.py": "from fastapi import FastAPI\nfrom .models import X\nserver: FastAPI = FastAPI()\n", "api/models.py": "X = 1"}
        self.assertEqual(("app", ".", "api.main:server", 8000), self.look(files, "api/main.py"))

    def test_finds_the_way_to_start(self):
        script = "import os, uvicorn\nfrom fastapi import FastAPI\napp = FastAPI()\nif __name__ == '__main__':\n    uvicorn.run('main:app', port=int(os.getenv('PORT', 9001)), reload=True)\n"
        self.assertEqual(("script", ".", "main:app", 9001), self.look({"main.py": script}, "main.py"))
        runner = "from shop import create_app\napp = create_app()\nif __name__ == '__main__':\n    app.run(debug=True)\n"
        self.assertEqual(("script", ".", "run:None", 5000), self.look({"run.py": runner, "shop/__init__.py": ""}, "run.py"))
        factory = "from flask import Flask\ndef create_app(config=None):\n    app = Flask(__name__)\n    return app\n"
        self.assertEqual(("factory", ".", "shop:create_app", 5000), self.look({"shop/__init__.py": factory}, "shop/__init__.py"))

    def test_other_files_are_not_apps(self):
        self.assertIsNone(self.look({"tool.py": "import subprocess\nif __name__ == '__main__':\n    subprocess.run('x')\n"}, "tool.py"))
        self.assertIsNone(self.look({"manage.py": "print(1)"}, "manage.py"))


if __name__ == "__main__":
    unittest.main()
