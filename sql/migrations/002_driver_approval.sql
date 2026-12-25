-- Lets administrators approve drivers inside the app. Run once in Supabase SQL Editor, after 001.
-- Additive and repeatable: nothing is removed.
BEGIN;
ALTER TABLE users ADD COLUMN IF NOT EXISTS is_admin BOOLEAN NOT NULL DEFAULT FALSE;
ALTER TABLE users ADD COLUMN IF NOT EXISTS driver_declined BOOLEAN NOT NULL DEFAULT FALSE;
COMMIT;

-- Make yourself the administrator (only possible here, never from the app). Use your own account, not a demo one:
-- UPDATE users SET is_admin = TRUE WHERE email = 'you@example.com';
