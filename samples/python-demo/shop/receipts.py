"""Work that goes on after the page already has its answer."""

import logging
import time

logger = logging.getLogger(__name__)


def send_receipt(order_id: int):
    """Writes the receipt of an order and sends it. In this demo nothing is really sent."""
    text = write_receipt(order_id)
    time.sleep(0.3)
    logger.info("Receipt sent: %s", text)


def write_receipt(order_id: int):
    return f"Thank you for order {order_id}"
