## Why

Labs and workshops sell materials such as acrylic glass or finnboard to their users. Today stock, prices and sales are kept outside Slotter. Users cannot see what is available, and staff cannot trace where stock went.

## What Changes

- Materials with name, type, unit, price and stock. All signed-in users see stock and prices.
- Staff ("Sell materials") sell one or more materials at once, optionally to a named buyer, take material for internal use without payment, cancel sales and write off quantities with a reason.
- Administrators ("Manage materials") create, change and delete materials and record deliveries.
- Stocktaking ("Take inventory"): count, check differences, complete. Only completing corrects the stock. Sales can continue meanwhile.
- Every stock change is listed in a history per material. Stock never becomes negative.
- Users see their own purchases.
- Backups get a section "materials", data cleanup a section "material sales".

Out of scope: online payment, open/paid status of sales, reservations, cutting and offcuts, low-stock warnings, links to bookings, cash register functions (receipts, fiscal records).

## Capabilities

### New Capabilities

- `materials`: material data, stock, deliveries, write-offs, history, permission
- `material-sales`: sales, internal use, cancellation, own purchases, revenue
- `stocktaking`: counting and correcting the stock
- `material-shop-ui`: pages, navigation entries and localization

### Modified Capabilities

- `backups`: section materials and its dependency
- `data-cleanup`: section material sales
- `data-cleanup-ui`: section on the page

## Impact

- New folder `Slotter/Materials/`, pages in `Components/Pages/Materials/`, one migration with six tables
- Three permissions in a new category "Materials"
- Backup format version 2; files of version 1 stay restorable
- Existing installations: no role gets the new permissions except `Administrator`
