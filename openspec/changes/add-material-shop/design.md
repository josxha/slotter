## Context

Slotter has no stock or sales data. Prices exist only for bookings and events, whose payment status is a list of `Payment` rows.

## Goals / Non-Goals

**Goals:** traceable stock, correct results with parallel sales and stocktaking, no personal data beyond what is needed.

**Non-Goals:** cash register, payment status of sales, reservations.

## Decisions

### Stock as a column plus movements

`Material.Stock` holds the current quantity; every change adds a `StockMovement` with signed quantity, resulting stock, kind, actor and reason in the same transaction. All changes go through `StockLedger.Apply`, which rejects a negative result; a check constraint is the fallback. The write lock (decision on `WriteLock`) serializes them. Alternative: sum the movements on read (every list needs an aggregate).

### Internal use is a sale of another kind

`MaterialSale.Kind` is `Sale` or `InternalUse`. Both have lines with material, quantity and the price at that time. For internal use the total is 0 and the lines give the material value. Alternative: a separate table (duplicates lines, list, cancellation and cleanup).

### A sale is paid when it is recorded

No `Payment` rows. The selling page sends the price it shows with each line; the service rejects the sale if it differs, so the seller never collects another amount than recorded. Cancelling returns the quantities; a refund happens outside Slotter.

### Stocktaking stores the stock at counting time

A line stores the counted quantity and `StockAtCount`. The difference is `Counted - StockAtCount`; completing adds it to the current stock. Movements after counting stay correct without pausing sales. If the result would be negative, completing is rejected, names the material and removes its count, so the material is counted anew. One open stocktaking at a time (partial unique index). Alternative: set the stock to the counted quantity (loses sales made after counting).

### Quantities

`numeric(12,3)`. Pieces and sheets accept whole numbers, other units up to 3 decimals. The unit is fixed after creation, because the history has no unit of its own.

### Personal data

Buyer, seller and acting users are foreign keys with set null. The event log names the seller as actor but neither buyer nor purpose, because its entries are kept independently of the sale. Account deletion keeps sales, because revenue and stock depend on them; buyer and purpose are removed.

### Backup

Section `Materials` depends on `Users`. The format version becomes 2, so an older Slotter reports "newer format" instead of a damaged file. The upgrade step from 1 changes no record. The migration adds the section to the backup schedule only if the schedule still has the old default sections.

Only one stocktaking can be open, so a restore matches the open one of the backup with the open one of the system before it matches by ID (`BackupTable.SingleWhenNull`). Otherwise the restore would violate the unique index.

## Risks / Trade-offs

- Restoring only the materials section with "prefer backup" sets stock and history back to the backup → the restore preview lists the changed records.
- Sales are not fiscal records → stated in the documentation.

## Migration Plan

One migration adds the tables. Rolling back drops them with their data.
