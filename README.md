# Code Visual

Press a button in your app and see what happens in the backend: a 2D animation with simple text and the real file and line.
Everything runs on this computer.

## Run it

1. Double-click `start.cmd`. The demo shop (http://localhost:5200) and Code Visual (http://localhost:5100) both open.
2. Keep the two black windows open. They are running the apps.
3. On the Connect screen choose the folder `samples/demo-app`.
4. Press a button in the demo shop. The Live screen shows what happened.

On the Live screen:

- You see only the last thing you did in your app. A new action opens by itself and waits at step 1. Older ones are in **History**.
- If you are reading and something new happens, press **Show the newest**.
- **The picture** shows one action as a small 3D model: a laptop for the page, a gate with the address of the API, a front desk for the controller, a worker for the service, a drum for the database and a cloud for another program. The blue road shows which way the work goes, and the slip says which function runs. Only the middle plate is the backend. Every name is a real class or table of your app, and the numbers are the steps in order. Hold the picture with the mouse and pull it to the side to turn it slowly all the way around. It turns back to the front when the mouse leaves it.
- **The text below the picture** is the only thing to read. It says in one short sentence what happens now. The small arrow shows in which box.
- **How it works** explains the whole action: what it is for, what the backend does one by one, and what happened this time.
- **How the API call happens** shows which API, function or database command ran in which step, with the same numbers as the picture. It moves along with Next and Back. The step you are at is open: who called it, its file, line and code, and what it calls next.
- **Uses** names the ready-made library or outside service of a step, such as OpenCV or Azure file storage.
- **See this work** opens the background work that a click started, such as turning an uploaded PDF into pictures. Try it with the Upload button of the demo shop. A step that ran for every page is shown once, with how often it ran.

Work that another program does, such as a separate AI service, is not recorded. Only the call to it is.
  **All steps** lets you jump to any step. **Code of this step** shows the code, the data and the reason.
- **Next** and **Back** go one step at a time. Nothing moves by itself.
- All texts are made from your real code, names, data and SQL. No AI is needed.

## Use it with your own project

This works with any backend on .NET 8 or later, and with Python backends made with FastAPI, Flask or Django. Nothing in the project's folder is changed.

1. On the Connect screen press **Choose folder** and pick your project. **Disconnect folder** lets go of it again: Live and History are then empty, and your files stay as they are.
2. If your backend is already running, stop it (Ctrl+C in its window).
3. Press **Run** next to your backend. A new window builds and starts it. Keep that window open.
4. When it says **Connected**, start your frontend the usual way and press any button in your app.

It is your real app with its real database, so Save and Delete really change data.

The build goes into the `builds` folder here. You can delete that folder at any time.
Logs are missing for .NET apps that use Serilog. Backends in other languages cannot be animated yet, but the Folder map works for them.

The Run button uses `run-with-code-visual.ps1`. You can also use it by hand:

```
powershell -ExecutionPolicy Bypass -File run-with-code-visual.ps1 "C:\path\to\Backend\MyApp.API"
```

## Python backends

The steps are the same: **Choose folder**, then **Run**. Nothing has to be installed for Code Visual, and nothing is added to your code.

- You need Python 3.8 or later. If your project has its own environment (a folder such as `.venv` or `venv`), it is found and used by itself.
- To make one, open a terminal in your project and run `py -m venv .venv`, then `.venv\Scripts\pip install -r requirements.txt`.
- After you change your code, stop the backend and press **Run** again. It does not reload by itself here.
- A function that is in no class shows the name of its file, such as `order_service.py`.
- It is off when `ENV`, `APP_ENV`, `FLASK_ENV` or a similar setting says production, and in Django when `DEBUG` is False.

What is recorded: your own functions, the databases of SQLAlchemy and Django, SQLite, PostgreSQL and MySQL, calls to other programs (requests, httpx, aiohttp, urllib, boto3), logs, and background work.
What is not recorded: MongoDB, Celery workers, functions whose name starts with `_`, and functions with `yield`.

To try it, run this once in `samples/python-demo`, then choose that folder and press **Run**. The demo opens at http://localhost:5300.

```
py -m venv .venv
.venv\Scripts\pip install -r requirements.txt
```

## Or add it to your .NET app's code

Then it is always there when you run the app, without the Run button.

In the app's `.csproj` (change the path to match your computer):

```xml
<ProjectReference Include="C:\...\visual code\recorder-dotnet\CodeVisual.Recorder.csproj" />
```

In `Program.cs`, right before `builder.Build()`:

```csharp
using CodeVisual.Recorder;

builder.AddCodeVisual();
```

This Recorder only runs in Development mode. It needs .NET 8 or later.

## Read it in Roman Hindi

Press the button with the sun and the moon at the top to change between light and dark colors. Code Visual remembers your choice.

Press **Lang** on the Live screen to change every explanation to Roman Hindi, and again for English. It is free and works on this computer: the sentences of Code Visual are in `web/src/roman`, and comments from developers go through the translator that is built into new versions of Chrome and Edge. The browser downloads its Hindi file once. Translated comments can be a bit wrong, so move the mouse over one to see the English text.

## Add AI explanations (optional)

Install Ollama, then run `ollama pull qwen2.5-coder:7b`. You can change the model in `connector/appsettings.json`.

## Folders

| Folder | What it does |
|---|---|
| recorder-dotnet | Goes inside the user's .NET app and records steps and logs |
| recorder-python | Starts the user's Python app and records the same |
| connector | Receives steps, puts them in order, finds the code, sends it all to the website |
| web | The React website |
| samples/demo-app | A small .NET app for learning and testing |
| samples/python-demo | The same idea in Python |
| tests | Automatic tests: `cd tests`, then `dotnet test`. For the website: `cd web`, then `npm test`. For Python: `python -m unittest discover recorder-python/tests`, with fastapi, sqlalchemy, httpx, flask, django and djangorestframework installed |

To work on the website: `cd web`, `npm run dev`, then open http://localhost:5190. The Connector must be running too.
