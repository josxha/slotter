## 1. Domain and data

- [x] 1.1 Entities, rules (`MaterialRules`, `StockLedger`) and quantity format in `Slotter/Materials/`; verified by `MaterialRulesTests`
- [x] 1.2 Model configuration and migration `AddMaterials`, backup schedule updated only from the old default; verified by `DatabaseMigrationTests`
- [x] 1.3 Permissions, category, event types, texts (en, de); verified by `RoleRulesTests` and `EventTextTests`

## 2. Services

- [x] 2.1 `MaterialService`: data, deliveries, write-offs, history, deletion; verified by `MaterialServiceTests`
- [x] 2.2 `MaterialSaleService`: sale, internal use, cancellation, lists, sums; verified by `MaterialSaleServiceTests`
- [x] 2.3 `StocktakingService`: start, count, complete, discard; verified by `StocktakingServiceTests`
- [x] 2.4 Account deletion and data cleanup section; verified by `MaterialSaleServiceTests` and `DataCleanupServiceTests`
- [x] 2.5 Backup section and format version 2; verified by `BackupFormatTests` and `BackupServiceTests`

## 3. Pages

- [x] 3.1 Materials, form, stock, selling, sales, purchases and stocktaking pages; verified by `MaterialPagesTests`
- [x] 3.2 Navigation entries; verified by `NavMenuTests`

## 4. Acceptance tests and documentation

- [x] 4.1 Bind all scenarios and list them in `covered-scenarios.txt`
- [x] 4.2 Feature page `docs/features/materials.md`, overview pages, README, roles, backups and data cleanup pages, architecture, decision log
- [x] 4.3 `openspec validate --all --strict`, `dotnet test Slotter.Tests` in full (model and DI change)

## 5. Review findings

- [x] 5.1 Reject a sale if a shown price changed; verified by `MaterialSaleServiceTests` and `MaterialPagesTests`
- [x] 5.2 Remove the counts to repeat when completing is rejected; verified by `StocktakingServiceTests` and `MaterialPagesTests`
- [x] 5.3 Match open stocktakings when restoring; verified by `MaterialDataTests`
- [x] 5.4 Bind the new scenarios and list them in `covered-scenarios.txt`
