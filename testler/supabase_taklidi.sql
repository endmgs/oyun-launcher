-- Yerel PostgreSQL'i Supabase'e benzetir: roller, auth.users ve auth.uid(). Supabase'de CALISTIRMA.
create role anon nologin; create role authenticated nologin;
create schema auth; grant usage on schema auth to anon, authenticated;
create table auth.users (id uuid primary key, raw_user_meta_data jsonb);
create function auth.uid() returns uuid language sql stable as $$
  select nullif(nullif(current_setting('request.jwt.claims', true), '')::jsonb ->> 'sub', '')::uuid $$;
grant usage on schema public to anon, authenticated;
-- Supabase'in eski varsayilani: yeni tablo ve islevler herkese acik gelir. Kurulum bunu kapatmali.
alter default privileges in schema public grant all on tables to anon, authenticated;
alter default privileges in schema public grant execute on functions to anon, authenticated;
