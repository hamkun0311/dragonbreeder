# Archer inventory seed

`archer_inventory_seed.json` is a temporary inventory UI fixture for a player
whose active class is Archer. It contains six independent equipment instances:
helmet, armor, bow, arrow, gloves, and ring. Their grades are D, D, C, C, B,
and A. The instance IDs are unique and prefixed `dev_` so they can be found
later. The `itemType`, `equipmentSlot`, and grade combinations match
`Data/Equipment_Master.csv`. Existing accounts seeded with the previous
`arrows` or `head` values are read through a compatibility mapping in Unity.

To seed an account in PlayFab Game Manager:

1. Open **Players**, select the intended PlayFab player, then open **Player
   Data (Title)** and its **Read Only** section.
2. Confirm `DB_Equipment_000` does not already exist. If it does, append these
   six items to its `items` array instead of replacing the key.
3. Create key `DB_Equipment_000`, with the entire JSON file as its value.
4. Save, then restart the game so the client loads a new snapshot. The current
   client only loads once after login; a scene change does not refresh data.

This fixture has empty `options` arrays because equipment options have not
been finalized in the current design. It is for inventory display/sorting
development. Enhancement cannot use these test items as-is, and the current
game has no inventory panel yet. No Gold, Ruby, or loadout data is changed.
