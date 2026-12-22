# Materials

Sell materials such as acrylic glass, board or filament and keep track of the stock. Every size or thickness is a material of its own with a type, a unit (piece, sheet, metre, kilogram, …), a price per unit and a stock.

![List of materials with price and stock](../images/screenshots/materials.png){ .screenshot }

## See materials and purchases

Every signed-in user sees the offered materials with price and stock under **Materials**, and the materials they bought under **My purchases**.

## Sell and use internally

With the permission "Sell materials", record a sale under **Sell materials**: choose one or several materials with quantities and, if you like, the buyer. If a price changes while you enter the sale, the new price is shown before anything is recorded. A sale counts as paid when it is recorded; Slotter takes no payments.

Choose **Internal use** for material that is not paid, for example for a workshop or a repair. It has no buyer and an amount of zero. You can enter what it is for.

![Selling two materials to a user](../images/screenshots/material-sell.png){ .screenshot }

**Material sales** lists sales and internal use of a period with the revenue and, separately, the value of the material used internally. Cancel an entry that was recorded by mistake; the material returns to the stock.

![Sales of a month with revenue and internal use](../images/screenshots/material-sales.png){ .screenshot }

## Manage the stock

- With "Manage materials", create materials, change their prices and record deliveries. A new price does not change earlier sales.
- With "Sell materials" or "Manage materials", write off broken or lost material with a reason.
- The stock page of a material shows every change with date and person.
- Material that was sold or used stays in the history. Set it to not offered to hide it from users.

## Stocktaking

With the permission "Take inventory", start a stocktaking, enter the counted quantities and check the differences. The stock changes only when you complete the stocktaking. Selling can go on meanwhile; sales and deliveries after a material was counted are taken into account.

![Stocktaking with counted quantities and differences](../images/screenshots/stocktaking.png){ .screenshot }

## Rules

[Materials spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-material-shop/specs/materials/spec.md), [material sales spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-material-shop/specs/material-sales/spec.md), [stocktaking spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-material-shop/specs/stocktaking/spec.md), [material shop UI spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-material-shop/specs/material-shop-ui/spec.md).
