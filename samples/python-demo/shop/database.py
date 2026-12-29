"""The database of the demo. It is only in memory, so it is empty again after every start."""

from sqlalchemy import create_engine
from sqlalchemy.orm import sessionmaker
from sqlalchemy.pool import StaticPool

from .models import Base, Stock

engine = create_engine("sqlite://", poolclass=StaticPool, connect_args={"check_same_thread": False})
Session = sessionmaker(engine, expire_on_commit=False)


def create_tables():
    Base.metadata.create_all(engine)
    with Session() as db:
        db.add_all([Stock(item="Pen", left=10), Stock(item="Notebook", left=3)])
        db.commit()


def get_db():
    with Session() as db:
        yield db
