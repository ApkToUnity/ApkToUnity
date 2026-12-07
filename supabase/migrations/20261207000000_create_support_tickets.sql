create table if not exists public.support_tickets (
  id uuid primary key default gen_random_uuid(),
  name text not null check (char_length(btrim(name)) between 1 and 80),
  email text not null check (
    char_length(email) between 3 and 254
    and email ~* '^[^[:space:]@]+@[^[:space:]@]+\.[^[:space:]@]+$'
  ),
  category text not null check (
    category in ('installation', 'extraction', 'asset-ripper', 'bug-report', 'other')
  ),
  subject text not null check (char_length(btrim(subject)) between 3 and 120),
  message text not null check (char_length(btrim(message)) between 20 and 5000),
  created_at timestamptz not null default now()
);

alter table public.support_tickets enable row level security;

revoke all on table public.support_tickets from public, anon, authenticated;
grant insert (name, email, category, subject, message)
  on table public.support_tickets to anon;

drop policy if exists "Public can submit support tickets" on public.support_tickets;
create policy "Public can submit support tickets"
  on public.support_tickets
  for insert
  to anon
  with check (
    char_length(btrim(name)) between 1 and 80
    and char_length(email) between 3 and 254
    and email ~* '^[^[:space:]@]+@[^[:space:]@]+\.[^[:space:]@]+$'
    and category in ('installation', 'extraction', 'asset-ripper', 'bug-report', 'other')
    and char_length(btrim(subject)) between 3 and 120
    and char_length(btrim(message)) between 20 and 5000
  );