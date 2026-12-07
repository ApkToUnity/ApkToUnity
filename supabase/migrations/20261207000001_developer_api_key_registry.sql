create schema if not exists private;
revoke all on schema private from public, anon, authenticated;
grant usage on schema private to service_role;

create table if not exists private.developer_api_keys (
  id uuid primary key default gen_random_uuid(),
  user_id uuid not null references auth.users(id) on delete cascade,
  name text not null check (char_length(btrim(name)) between 1 and 80),
  key_prefix text not null,
  key_hash text not null unique,
  created_at timestamptz not null default now(),
  last_used_at timestamptz,
  expires_at timestamptz,
  revoked_at timestamptz
);

alter table private.developer_api_keys enable row level security;
revoke all on private.developer_api_keys from public, anon, authenticated;
grant select, insert, update, delete on private.developer_api_keys to service_role;

create index if not exists developer_api_keys_user_id_idx
  on private.developer_api_keys(user_id);
create index if not exists developer_api_keys_active_idx
  on private.developer_api_keys(key_prefix)
  where revoked_at is null;
