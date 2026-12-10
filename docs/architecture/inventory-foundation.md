# Task 2B inventory foundation

- `RoomType` is the sellable category. `Room` is a physical unit; no booking or physical-room assignment is implemented here.
- Each `InventoryDay` has a configured physical capacity no greater than the count of available physical rooms. Manual blocks and maintenance reduce sellable capacity. A missing day sells zero rooms.
- In-memory reservation holds require available capacity on every night, acquire one lock for the entire stay, and reserve the same room quantity on each night. Expiry or release restores each night. Reducing room availability or adding maintenance is rejected when it would overbook an existing hold.
- `RatePlan` owns dated base prices. Tax, fees, booking price snapshots and payment policy are outside Task 2B.
- Public availability requires an active organization and a published active property. No publication endpoint is added here, so draft properties are hidden.
- The current storage is process-local and is not a production concurrency or persistence solution. A later SQL Server adapter must enforce these invariants transactionally.
