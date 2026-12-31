# Dragon Breeder development API

The Mac mini service listens on `127.0.0.1:18080`. From Windows, start an SSH tunnel with `ssh -N -L 18080:127.0.0.1:18080 dragonbreeder-mac`, then use `http://127.0.0.1:18080` while the tunnel is open. `GET /healthz` checks access to the game schema.

The other routes require `Authorization: Bearer <API_TOKEN>`. The token is in `~/.config/dragonbreeder-dev/api.env` on the Mac. Keep it on developer machines. It identifies one developer profile and does not represent a PlayFab or customer identity.

| Method | Path | Input |
| --- | --- | --- |
| POST | `/v1/profile` | JSON object with `classId` set to `warrior`, `archer`, `wizard`, or `priest` |
| GET | `/v1/character-state` | Returns revision, balances and documents for the developer profile |
| POST | `/v1/character-state` | Final character snapshot with `requestId`, `revision`, `expectedGold`, `gold`, `characterTrainingGold`, and `documents` |

Use the three character documents `DB_Profile_v1`, `DB_Loadout_v1` and `DB_Characters_v1` when saving. Each entry in `documents` has `key`, `before` (the exact JSON string from the read), and `json` (the desired JSON string). Retrying the same request body returns the committed receipt. Read the latest state before preparing a new request after a revision conflict. Other pending gameplay documents continue to use the existing client path.

On the Mac, keep `Api/` and the sibling `PlayFab/dragonbreeder.cloud.js` together under the deployment directory. After `setup-dev-postgres.sh`, run `sh Api/install-dev-api.sh` from the deployment directory. It installs locked dependencies, applies `schema.sql`, and registers the `com.dragonbreeder.dev-api` user LaunchAgent. The API and OrbStack run in the macOS user session. Logs are in `~/.config/dragonbreeder-dev/`.

## Unity Editor transport

Deploy `PlayFab/dragonbreeder.deploy.js` alongside `dragonbreeder.cloud.js` after verifying the shop bundle with `python Backend/PlayFab/build-shop-deployment.py --check`. The Editor reads its game state from `GET /v1/runtime/player` and sends existing commands to `POST /v1/runtime/command` with `{ "command": "...", "args": {} }`. The PostgreSQL transaction serializes command application and persists command outcomes alongside player state. The development bearer token is read from `UserSettings/DragonBreederDevApi.token` on Editor startup. Keep this local file outside version control. Close the Editor and remove the local token to select the existing PlayFab runtime path on the next start. The established offline test mode still takes priority.

After copying `PlayFab/shop-items.generated.json` alongside the bundle, run `node Api/verify-dev-api.mjs` on the Mac. The verification uses an isolated temporary player, exercises persisted shop and character updates, and removes its fixture afterward.

The Unity Editor menu **DragonBreeder → 테스트 → 실제 PlayerData 아이템 추가** can use the development API after creating a profile. To authorize it, set `DEV_INVENTORY_GRANT_PLAYER=local-developer` in the Mac's private `api.env` and restart the service. The server authorizes only that profile and reuses the existing catalog validation, inventory limits, and durable grant receipts.

## PlayFab migration rehearsal

Set `PLAYFAB_EXPORT_SECRET` outside the project on an authorized operator machine. `node Api/export-playfab-player.mjs TITLE_ID PLAYER_ID /private/path/snapshot.json` reads the account twice and refuses a changing snapshot. It exports game data and the display name. `node Api/stage-playfab-export.mjs /private/path/snapshot.json` checks compatibility without writing PostgreSQL. An explicit `--stage` stores the snapshot in the administrator-only `game.playfab_import_staging` table. The developer API continues to use its separate local profile. Staging protects against overwriting a different snapshot and rejects pending transactions or legacy inventory without a migration mapping. A live cutover requires separate verification of account identity mapping, the write freeze and purchase reconciliation.

Cash purchases and rewarded ads stay disabled until provider verification is wired. Activate those features only with a configured store package, verified SKU mapping, AdMob units and an HTTPS server-side verification callback. Keep `Backend/PlayFab/shop-integration.md` as the source for proof binding and reward confirmation behavior.

## Account request limits

Set `API_RATE_LIMIT_MODE=account` in the service configuration to enable the production rate policy. Development defaults to `off`. Authenticated accounts refill 30 read requests and 10 write requests per second, with burst capacities of 60 reads and 20 writes. Shop state, shop quotes, rules and growth previews consume the read bucket even though they use the command POST route. Recovery commands may write and use the write bucket. A rejected request returns HTTP `429` with `Retry-After` before it reaches the database. Retry a saved transaction with its original request ID and payload.

The buckets are held in the API process. A deployment with multiple API replicas needs shared rate-limit state or account-affine routing to enforce these quotas across replicas. There is no global throttle in this policy.
