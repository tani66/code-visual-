"""Takes the messages about orders from the browser."""

from fastapi import APIRouter, BackgroundTasks, Depends
from pydantic import BaseModel, Field
from sqlalchemy.orm import Session

from . import order_service
from .database import get_db
from .receipts import send_receipt

router = APIRouter(prefix="/api/orders")


class NewOrder(BaseModel):
    item: str
    quantity: int = Field(gt=0)


@router.post("", status_code=201)
def create_order(new_order: NewOrder, background: BackgroundTasks, db: Session = Depends(get_db)):
    """Save was clicked: the order is written down, and the things are taken out of the stock."""
    order = order_service.create_order(db, new_order.item, new_order.quantity)
    background.add_task(send_receipt, order.id)
    return order


@router.get("")
def list_orders(db: Session = Depends(get_db)):
    return order_service.list_orders(db)


@router.post("/{order_id}/pay")
def pay_order(order_id: int, db: Session = Depends(get_db)):
    """Pay was clicked: a new order becomes paid."""
    return order_service.pay_order(db, order_id)


@router.delete("/{order_id}", status_code=204)
def cancel_order(order_id: int, db: Session = Depends(get_db)):
    order_service.cancel_order(db, order_id)
