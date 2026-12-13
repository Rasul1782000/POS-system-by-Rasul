#!/usr/bin/env python3

import json
import os
import sys
import time
import urllib.error
import urllib.request


BASE_URL = os.environ.get("POS_BASE_URL", "http://127.0.0.1:18080").rstrip("/")
IMAGE_COUNT = 10
TRANSACTION_COUNT = 10


def request(path, payload=None):
    body = None if payload is None else json.dumps(payload).encode("utf-8")
    headers = {"Content-Type": "application/json"} if body is not None else {}
    req = urllib.request.Request(BASE_URL + path, data=body, headers=headers)
    with urllib.request.urlopen(req, timeout=10) as response:
        response_body = response.read()
        content_type = response.headers.get("Content-Type", "")
        if "application/json" in content_type:
            return json.loads(response_body)
        return response_body


def wait_for_application():
    deadline = time.monotonic() + 180
    while time.monotonic() < deadline:
        try:
            request("/api/products")
            return
        except (OSError, urllib.error.URLError, urllib.error.HTTPError):
            time.sleep(2)
    raise RuntimeError("POS API did not become ready with database access within 180 seconds")


def run():
    wait_for_application()

    home = request("/")
    if b"<app-root" not in home:
        raise AssertionError("Combined image did not serve the Angular application at /")

    products = []
    for index in range(1, IMAGE_COUNT + 1):
        image_url = f"/images/products/GRC-{index:03}.jpg"
        product = request(
            "/api/products",
            {
                "storeId": "ci",
                "sku": f"CI-{os.environ.get('BUILD_NUMBER', 'LOCAL')}-{index:02}",
                "name": f"CI test product {index}",
                "categoryId": "CI Test",
                "price": {"sell": 1.00, "cost": 0.50},
                "stock": {"quantity": 5, "threshold": 1},
                "active": True,
                "allowNegativeStock": False,
                "imageUrl": image_url,
                "variants": [],
            },
        )
        if not product.get("id"):
            raise AssertionError(f"Product {index} was not saved to the database")
        if request(image_url)[:3] != b"\xff\xd8\xff":
            raise AssertionError(f"Product image {image_url} did not return a JPEG")
        products.append(product)

    saved_products = request("/api/products?storeId=ci")
    if len(saved_products) != IMAGE_COUNT:
        raise AssertionError(f"Expected {IMAGE_COUNT} saved test products, got {len(saved_products)}")

    bill_ids = []
    for product in products:
        bill = request(
            "/api/pos/bills",
            {
                "storeId": "ci",
                "paymentMethod": "Cash",
                "discount": 0,
                "lines": [
                    {
                        "productId": product["id"],
                        "quantity": 1,
                        "packMultiplier": 1,
                        "unitPrice": 1.00,
                    }
                ],
            },
        )
        if bill.get("total") != 1.05 or not bill.get("billId"):
            raise AssertionError("Checkout returned an unexpected total or no bill ID")
        bill_ids.append(bill["billId"])

    bills = request("/api/pos/bills?take=50")
    saved_bill_ids = {bill["id"] for bill in bills}
    if len(bill_ids) != TRANSACTION_COUNT or not set(bill_ids).issubset(saved_bill_ids):
        raise AssertionError(f"Expected {TRANSACTION_COUNT} committed transactions in the database")

    saved_products = request("/api/products?storeId=ci")
    if any(product["stock"]["quantity"] != 4 for product in saved_products):
        raise AssertionError("Checkout did not persist the expected stock deductions")

    print(
        f"PASS: Angular UI, {IMAGE_COUNT} database-backed products/images, "
        f"{TRANSACTION_COUNT} committed transactions, totals, and stock updates."
    )


if __name__ == "__main__":
    try:
        run()
    except Exception as error:
        print(f"FAIL: {error}", file=sys.stderr)
        sys.exit(1)
