## ADDED Requirements

### Requirement: Old material sales
The material sales section SHALL affect sales and internal use, including cancelled ones, recorded before the cutoff. Mode "anonymize" SHALL remove buyer, seller, cancelling user and purpose; materials, quantities, prices and times SHALL stay. Mode "delete" SHALL delete them. Stock and stock history SHALL stay in both modes, without the acting users of the affected sales. Already anonymized sales SHALL NOT count for "anonymize".

#### Scenario: Anonymize a material sale
- **GIVEN** a material sale to "jdoe" from two years ago
- **WHEN** material sales before one year ago are anonymized
- **THEN** the sale still exists with its total and without buyer and seller

#### Scenario: Delete a material sale
- **GIVEN** a material sale to "jdoe" from two years ago
- **WHEN** material sales before one year ago are deleted
- **THEN** the sale no longer exists and the stock is unchanged
