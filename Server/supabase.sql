-- RUNE server: public player cards and run rankings, on Supabase (PostgreSQL).
-- Run once in the project's SQL editor. Safe to run again.
--
-- Privacy: holds only the username, class, level, title, banner and best runs. No steps, body data, calories or places.
-- The email stays in Supabase Auth and is never readable by players.
-- Scores are sent by the phone, so a cheater can forge them. The limits below stop only absurd values.

create table if not exists public.profiles (
  id         uuid primary key references auth.users (id) on delete cascade,
  username   text not null check (username = btrim(username) and char_length(username) between 3 and 20),
  class_id   text not null default '' check (char_length(class_id) <= 40),
  level      integer not null default 1 check (level between 1 and 1000),
  title_id   text not null default '' check (char_length(title_id) <= 60),
  banner_id  text not null default '' check (char_length(banner_id) <= 60),
  created_at timestamptz not null default now()
);
create unique index if not exists profiles_username_key on public.profiles (lower(username));

-- metric: 0 farthest run (metres), 1 longest run (seconds moving). scope: 0 day, 1 season, 2 all time, 3 week.
create table if not exists public.scores (
  user_id    uuid not null references public.profiles (id) on delete cascade,
  metric     smallint not null check (metric in (0, 1)),
  scope      smallint not null check (scope in (0, 1, 2, 3)),
  period     integer not null,
  value      integer not null check (value > 0),
  updated_at timestamptz not null default now(),
  primary key (metric, scope, period, user_id),
  check ((metric = 0 and value <= 200000) or (metric = 1 and value <= 86400))
);
create index if not exists scores_rank on public.scores (metric, scope, period, value desc);
create index if not exists scores_user on public.scores (user_id);

-- Players touch the tables only through the functions below, except for reading their own card.
alter table public.profiles enable row level security;
alter table public.scores enable row level security;
revoke all on public.profiles, public.scores from anon, authenticated;
grant select on public.profiles to authenticated;
drop policy if exists "own card" on public.profiles;
create policy "own card" on public.profiles for select to authenticated using (id = (select auth.uid()));

create or replace function public.set_username(p_name text) returns void
language plpgsql security definer set search_path = '' as $$
begin
  if auth.uid() is null then raise exception 'not logged in' using errcode = '42501'; end if;
  insert into public.profiles (id, username) values (auth.uid(), btrim(p_name))
  on conflict (id) do update set username = excluded.username;
end $$;

create or replace function public.submit_scores(p_class text, p_level integer, p_title text, p_banner text, p_scores jsonb) returns void
language plpgsql security definer set search_path = '' as $$
begin
  if auth.uid() is null then raise exception 'not logged in' using errcode = '42501'; end if;
  if jsonb_typeof(p_scores) <> 'array' or jsonb_array_length(p_scores) > 50 then raise exception 'bad scores' using errcode = '22023'; end if;
  update public.profiles set class_id = p_class, level = p_level, title_id = p_title, banner_id = p_banner where id = auth.uid();
  if not found then raise exception 'no username' using errcode = '42501'; end if;
  insert into public.scores as s (user_id, metric, scope, period, value)
  select auth.uid(), r.metric, r.scope, case when r.scope = 2 then 0 else r.period end, max(r.value)
  from jsonb_to_recordset(p_scores) as r (metric smallint, scope smallint, period integer, value integer)
  group by 2, 3, 4
  on conflict (metric, scope, period, user_id) do update
    set value = excluded.value, updated_at = now() where excluded.value > s.value;
end $$;

create or replace function public.leaderboard(p_metric integer, p_scope integer, p_period integer, p_max integer) returns jsonb
language plpgsql stable security definer set search_path = '' as $$
declare result jsonb;
begin
  if auth.uid() is null then raise exception 'not logged in' using errcode = '42501'; end if;
  with ranked as (
    select rank() over (order by s.value desc) as rank, s.user_id, s.value, s.updated_at
    from public.scores s where s.metric = p_metric and s.scope = p_scope and s.period = p_period
  ), rows as (
    select r.rank, r.updated_at, r.user_id = auth.uid() as is_me,
      row_number() over (order by r.rank, r.updated_at, r.user_id) as line,
      jsonb_build_object('rank', r.rank, 'id', p.id, 'username', p.username, 'class_id', p.class_id, 'level', p.level,
        'title_id', p.title_id, 'banner_id', p.banner_id, 'value', r.value, 'is_me', r.user_id = auth.uid()) as entry
    from ranked r join public.profiles p on p.id = r.user_id
  )
  select jsonb_build_object(
    'players', (select count(*) from rows),
    'entries', coalesce((select jsonb_agg(entry order by line) from rows where line <= least(greatest(p_max, 1), 100)), '[]'::jsonb),
    'me', (select entry from rows where is_me)) into result;
  return result;
end $$;

-- Deletes the log-in; the card and scores go with it.
create or replace function public.delete_account() returns void
language plpgsql security definer set search_path = '' as $$
begin
  if auth.uid() is null then raise exception 'not logged in' using errcode = '42501'; end if;
  delete from auth.users where id = auth.uid();
end $$;

revoke all on function public.set_username(text), public.submit_scores(text, integer, text, text, jsonb),
  public.leaderboard(integer, integer, integer, integer), public.delete_account() from public, anon;
grant execute on function public.set_username(text), public.submit_scores(text, integer, text, text, jsonb),
  public.leaderboard(integer, integer, integer, integer), public.delete_account() to authenticated;
