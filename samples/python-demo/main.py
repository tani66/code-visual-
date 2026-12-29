"""A small shop for trying Code Visual with Python. Every button on the page sends one message to the backend."""

import logging
from pathlib import Path

import uvicorn
from fastapi import FastAPI
from fastapi.responses import FileResponse

from shop import orders_api
from shop.database import create_tables

logging.basicConfig(level=logging.INFO)

app = FastAPI(title="Python demo shop")
app.include_router(orders_api.router)
create_tables()


@app.get("/")
def page():
    return FileResponse(Path(__file__).parent / "page.html")


if __name__ == "__main__":
    uvicorn.run(app, port=5300)
