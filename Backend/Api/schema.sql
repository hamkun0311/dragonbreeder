CREATE SCHEMA IF NOT EXISTS game;

CREATE TABLE IF NOT EXISTS game.players (
    id text PRIMARY KEY,
    revision integer NOT NULL DEFAULT 1 CHECK (revision > 0),
    gold integer NOT NULL DEFAULT 0 CHECK (gold >= 0),
    ruby integer NOT NULL DEFAULT 0 CHECK (ruby >= 0),
    documents jsonb NOT NULL CHECK (jsonb_typeof(documents) = 'object')
);

CREATE TABLE IF NOT EXISTS game.character_save_receipts (
    player_id text NOT NULL REFERENCES game.players(id),
    request_id text NOT NULL,
    payload_hash text NOT NULL,
    response jsonb NOT NULL,
    PRIMARY KEY (player_id, request_id)
);

GRANT USAGE ON SCHEMA game TO dragonbreeder_api;
GRANT SELECT, INSERT, UPDATE ON game.players TO dragonbreeder_api;
GRANT SELECT, INSERT ON game.character_save_receipts TO dragonbreeder_api;

ALTER TABLE game.players ADD COLUMN IF NOT EXISTS display_name text;
ALTER TABLE game.players ADD COLUMN IF NOT EXISTS internal_documents jsonb NOT NULL DEFAULT '{}'::jsonb;

CREATE TABLE IF NOT EXISTS game.command_receipts (
    player_id text NOT NULL REFERENCES game.players(id),
    command text NOT NULL,
    request_id text NOT NULL,
    payload_hash text NOT NULL,
    response jsonb NOT NULL,
    revision integer NOT NULL,
    PRIMARY KEY (player_id, command, request_id)
);

GRANT SELECT, INSERT ON game.command_receipts TO dragonbreeder_api;

CREATE TABLE IF NOT EXISTS game.playfab_import_staging (
    playfab_id text PRIMARY KEY,
    snapshot_hash text NOT NULL,
    snapshot jsonb NOT NULL,
    staged_at timestamptz NOT NULL DEFAULT now()
);
