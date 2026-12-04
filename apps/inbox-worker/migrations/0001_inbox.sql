-- ADR-007: isolated public write queue (Cloudflare D1). The Worker never knows the official database.
-- Times are Unix epoch milliseconds. Every query uses prepared statements with bound values.

-- Invites registered by the local admin (the HMAC signature alone is not enough: revocation and use limits live here).
CREATE TABLE invites (
  id TEXT PRIMARY KEY,
  kind TEXT NOT NULL CHECK (kind IN ('captain', 'player', 'competitor')),
  -- Players link created by a captain: valid only while the captain invite is valid.
  parent_id TEXT,
  season_id TEXT NOT NULL,
  team_id TEXT NOT NULL,
  expires_at INTEGER NOT NULL,
  max_uses INTEGER NOT NULL CHECK (max_uses BETWEEN 1 AND 100),
  uses INTEGER NOT NULL DEFAULT 0,
  revoked_at INTEGER,
  -- Player registrations are refused after this instant (short tournament start or end of the transfer window).
  registration_closes_at INTEGER
);

-- Accepted submissions waiting for the admin to pull them. Deleted on ack or after 30 days.
CREATE TABLE submissions (
  id TEXT PRIMARY KEY,
  invite_id TEXT NOT NULL,
  kind TEXT NOT NULL,
  payload TEXT NOT NULL,
  image_key TEXT,
  created_at INTEGER NOT NULL
);
CREATE INDEX ix_submissions_created ON submissions (created_at);

-- Usage log per invite (client = salted daily HMAC of the IP, never the IP itself). Deleted after 90 days.
CREATE TABLE invite_uses (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  invite_id TEXT NOT NULL,
  at INTEGER NOT NULL,
  action TEXT NOT NULL,
  result TEXT NOT NULL,
  client TEXT NOT NULL
);
CREATE INDEX ix_invite_uses_invite_at ON invite_uses (invite_id, at);
CREATE INDEX ix_invite_uses_at ON invite_uses (at);

-- What each sender sees about its own submissions (status pushed by the local admin). Deleted 90 days after the
-- last change. The label is the display name chosen by the player or a fixed text; nothing else personal.
CREATE TABLE receipts (
  id TEXT PRIMARY KEY,
  invite_id TEXT NOT NULL,
  season_id TEXT NOT NULL,
  team_id TEXT NOT NULL,
  kind TEXT NOT NULL,
  label TEXT NOT NULL,
  status TEXT NOT NULL CHECK (status IN ('pending', 'approved', 'rejected')),
  reason TEXT,
  created_at INTEGER NOT NULL,
  updated_at INTEGER NOT NULL
);
CREATE INDEX ix_receipts_scope ON receipts (season_id, team_id);
CREATE INDEX ix_receipts_invite ON receipts (invite_id);
CREATE INDEX ix_receipts_updated ON receipts (updated_at);
