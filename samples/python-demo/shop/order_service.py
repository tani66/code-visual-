"""The rules of the shop: what has to be right before an order is saved, paid or cancelled."""

import logging

from fastapi import HTTPException
from sqlalchemy import select
from sqlalchemy.orm import Session

from .models import Order, Stock

logger = logging.getLogger(__name__)


def create_order(db: Session, item: str, quantity: int):
    """Checks the stock and saves a new order."""
    stock = db.get(Stock, item)
    if stock is None:
        raise HTTPException(status_code=404, detail="We do not sell this item.")
    if stock.left < quantity:
        raise HTTPException(status_code=409, detail="There are not enough items left in the stock.")

    # Both changes are saved together, so the stock is always right.
    stock.left -= quantity
    order = Order(item=item, quantity=quantity)
    db.add(order)
    db.commit()
    logger.info("Order %s was created", order.id)
    return order


def list_orders(db: Session):
    """All orders, the newest first."""
    return db.scalars(select(Order).order_by(Order.id.desc())).all()


def pay_order(db: Session, order_id: int):
    """Marks an order as paid. An order can only be paid once."""
    order = find_order(db, order_id)
    if order.status == "paid":
        raise HTTPException(status_code=409, detail="This order is already paid.")
    order.status = "paid"
    db.commit()
    return order


def cancel_order(db: Session, order_id: int):
    """Removes an order and puts its items back into the stock."""
    order = find_order(db, order_id)
    stock = db.get(Stock, order.item)
    stock.left += order.quantity
    db.delete(order)
    db.commit()


def find_order(db: Session, order_id: int):
    order = db.get(Order, order_id)
    if order is None:
        raise HTTPException(status_code=404, detail="This order does not exist.")
    return order
