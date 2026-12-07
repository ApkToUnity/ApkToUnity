alter table public.developer_api_keys
  alter column user_id drop not null,
  add column if not exists management_secret_hash text;

create index if not exists developer_api_keys_management_secret_idx
  on public.developer_api_keys (management_secret_hash)
  where management_secret_hash is not null;

create table if not exists private.developer_key_creation_limits (
  ip_hash text primary key,
  window_started_at timestamptz not null default now(),
  create_count integer not null default 0
);
revoke all on private.developer_key_creation_limits from public, anon, authenticated;
grant select, insert, update, delete on private.developer_key_creation_limits to service_role;

create or replace function public.consume_developer_key_creation_limit(p_ip_hash text)
returns boolean
language plpgsql
security definer
set search_path = ''
as $$
declare
  current_count integer;
begin
  insert into private.developer_key_creation_limits(ip_hash, window_started_at, create_count)
  values (p_ip_hash, now(), 1)
  on conflict (ip_hash) do update
    set window_started_at = case
          when private.developer_key_creation_limits.window_started_at < now() - interval '24 hours'
          then now() else private.developer_key_creation_limits.window_started_at end,
        create_count = case
          when private.developer_key_creation_limits.window_started_at < now() - interval '24 hours'
          then 1 else private.developer_key_creation_limits.create_count + 1 end
  returning create_count into current_count;
  return current_count <= 5;
end;
$$;

revoke all on function public.consume_developer_key_creation_limit(text) from public, anon, authenticated;
grant execute on function public.consume_developer_key_creation_limit(text) to service_role;
