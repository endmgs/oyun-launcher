-- Endmgs Launcher arkadaslik sunucusu (Supabase).
-- Supabase panelinde SQL Editor'e yapistirip calistir. Tekrar calistirmak veriyi silmez.
--
-- Tablolara disaridan hic kimse dokunamaz. Launcher yalniz asagidaki islevleri cagirabilir,
-- her islev de cagirani auth.uid() ile taniyip yalniz onun gorebilecegini dondurur.

create table if not exists public.profiller (
  id       uuid primary key references auth.users (id) on delete cascade,
  ad       text not null unique check (ad ~ '^[a-z0-9_]{3,20}$'),
  avatar   text,
  oyun     text,                                   -- su an oynadigi oyunun kimligi
  gorulme  timestamptz not null default now(),     -- launcher'dan son haber
  acilis   timestamptz not null default now()
);

-- Her cift icin tek satir: a < b. kabul = false iken bekleyen istektir.
create table if not exists public.arkadasliklar (
  a        uuid not null references public.profiller (id) on delete cascade,
  b        uuid not null references public.profiller (id) on delete cascade,
  isteyen  uuid not null,
  kabul    boolean not null default false,
  zaman    timestamptz not null default now(),
  primary key (a, b),
  check (a < b),
  check (isteyen in (a, b))
);
create index if not exists arkadasliklar_b on public.arkadasliklar (b);

create table if not exists public.engeller (
  engelleyen uuid not null references public.profiller (id) on delete cascade,
  engellenen uuid not null references public.profiller (id) on delete cascade,
  zaman      timestamptz not null default now(),
  primary key (engelleyen, engellenen),
  check (engelleyen <> engellenen)
);
create index if not exists engeller_engellenen on public.engeller (engellenen);

alter table public.profiller     enable row level security;
alter table public.arkadasliklar enable row level security;
alter table public.engeller      enable row level security;
revoke all on public.profiller, public.arkadasliklar, public.engeller from public, anon, authenticated;

-- ---- ic islevler (disaridan cagrilamaz) ----------------------------------------------

-- Cagiranin kimligi. Giris yoksa ya da kullanici adi secilmemisse hata verir.
create or replace function public.ic_ben() returns uuid
language plpgsql stable security definer set search_path = '' as $$
declare k uuid := auth.uid();
begin
  if k is null then raise exception 'Önce giriş yapman gerekiyor.'; end if;
  if not exists (select 1 from public.profiller where id = k) then
    raise exception 'Önce bir kullanıcı adı seçmen gerekiyor.';
  end if;
  return k;
end $$;

-- Ayni cift icin gelen islemler siraya girsin (iki taraf ayni anda istek gonderebilir).
create or replace function public.ic_kilit(x uuid, y uuid) returns void
language sql volatile security definer set search_path = '' as $$
  select pg_catalog.pg_advisory_xact_lock(pg_catalog.hashtextextended(least(x, y)::text || greatest(x, y)::text, 0));
$$;

-- Discord profil resmi. Kullanici kendi ust verisini degistirebildigi icin adres burada denetlenir.
create or replace function public.ic_avatar(k uuid) returns text
language sql stable security definer set search_path = '' as $$
  select case when u.raw_user_meta_data ->> 'avatar_url' ~ '^https://cdn\.discordapp\.com/[A-Za-z0-9/_.-]{1,200}$'
              then u.raw_user_meta_data ->> 'avatar_url' end
  from auth.users u where u.id = k;
$$;

-- ---- launcher'in cagirdigi islevler -----------------------------------------------------

create or replace function public.profil_olustur(p_ad text) returns void
language plpgsql security definer set search_path = '' as $$
declare k uuid := auth.uid(); v_ad text := lower(trim(p_ad));
begin
  if k is null then raise exception 'Önce giriş yapman gerekiyor.'; end if;
  if v_ad is null or v_ad !~ '^[a-z0-9_]{3,20}$' then
    raise exception 'Kullanıcı adı 3-20 karakter olmalı; yalnız a-z, 0-9 ve _ kullanılabilir.';
  end if;
  if exists (select 1 from public.profiller where id = k) then raise exception 'Kullanıcı adın zaten var.'; end if;
  begin
    insert into public.profiller (id, ad, avatar) values (k, v_ad, public.ic_avatar(k));
  exception when unique_violation then
    raise exception 'Bu kullanıcı adı alınmış.';
  end;
end $$;

-- Launcher bunu 20 saniyede bir cagirir: "buradayim, sunu oynuyorum" der, listeyi alir.
create or replace function public.yokla(p_oyun text default null) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare k uuid := auth.uid(); v_oyun text; sonuc jsonb;
begin
  if k is null then raise exception 'Önce giriş yapman gerekiyor.'; end if;
  if p_oyun ~ '^[a-z0-9-]{1,64}$' then v_oyun := p_oyun; end if;
  update public.profiller set oyun = v_oyun, gorulme = now(), avatar = public.ic_avatar(k) where id = k;
  if not found then return jsonb_build_object('ben', null); end if;

  select jsonb_build_object(
    'ben', (select jsonb_build_object('id', p.id, 'ad', p.ad, 'avatar', p.avatar) from public.profiller p where p.id = k),
    'arkadaslar', coalesce((
      select jsonb_agg(jsonb_build_object(
        'id', p.id, 'ad', p.ad, 'avatar', p.avatar,
        'cevrimici', p.gorulme > now() - interval '60 seconds',
        'oyun', case when p.gorulme > now() - interval '60 seconds' then p.oyun end,
        'once', greatest(0, extract(epoch from now() - p.gorulme))::bigint) order by p.ad)
      from public.arkadasliklar f
      join public.profiller p on p.id = case when f.a = k then f.b else f.a end
      where k in (f.a, f.b) and f.kabul), '[]'),
    'gelen', coalesce((
      select jsonb_agg(jsonb_build_object('id', p.id, 'ad', p.ad, 'avatar', p.avatar) order by f.zaman)
      from public.arkadasliklar f join public.profiller p on p.id = f.isteyen
      where k in (f.a, f.b) and not f.kabul and f.isteyen <> k), '[]'),
    'giden', coalesce((
      select jsonb_agg(jsonb_build_object('id', p.id, 'ad', p.ad, 'avatar', p.avatar) order by f.zaman)
      from public.arkadasliklar f
      join public.profiller p on p.id = case when f.a = k then f.b else f.a end
      where f.isteyen = k and not f.kabul), '[]'),
    'engelli', coalesce((
      select jsonb_agg(jsonb_build_object('id', p.id, 'ad', p.ad, 'avatar', p.avatar) order by p.ad)
      from public.engeller e join public.profiller p on p.id = e.engellenen
      where e.engelleyen = k), '[]')
  ) into sonuc;
  return sonuc;
end $$;

-- Launcher kapanirken: 60 saniye beklemeden cevrimdisi gorun.
create or replace function public.cevrimdisi() returns void
language sql security definer set search_path = '' as $$
  update public.profiller set oyun = null, gorulme = now() - interval '61 seconds' where id = auth.uid();
$$;

-- 'eklendi' (karsi taraf da istemisti) ya da 'gonderildi' dondurur.
create or replace function public.istek_gonder(p_ad text) returns text
language plpgsql security definer set search_path = '' as $$
declare k uuid := public.ic_ben(); o uuid; f public.arkadasliklar;
begin
  select id into o from public.profiller where ad = lower(trim(p_ad));
  if o = k then raise exception 'Kendini ekleyemezsin.'; end if;
  if o is not null then
    perform public.ic_kilit(k, o);
    if exists (select 1 from public.engeller where engelleyen = k and engellenen = o) then
      raise exception 'Bu kişiyi engelledin. Eklemek için önce engeli kaldır.';
    end if;
  end if;
  -- Engellendigini belli etme: hic yokmus gibi davran.
  if o is null or exists (select 1 from public.engeller where engelleyen = o and engellenen = k) then
    raise exception 'Bu adda bir oyuncu bulunamadı.';
  end if;

  select * into f from public.arkadasliklar where a = least(k, o) and b = greatest(k, o);
  if found then
    if f.kabul then raise exception 'Bu kişi zaten arkadaşın.'; end if;
    if f.isteyen = k then raise exception 'Bu kişiye zaten istek gönderdin.'; end if;
    update public.arkadasliklar set kabul = true, zaman = now() where a = f.a and b = f.b;
    return 'eklendi';
  end if;
  if (select count(*) from public.arkadasliklar where isteyen = k and not kabul) >= 50 then
    raise exception 'Çok fazla bekleyen isteğin var. Önce birkaçını geri çek.';
  end if;
  insert into public.arkadasliklar (a, b, isteyen) values (least(k, o), greatest(k, o), k);
  return 'gonderildi';
end $$;

-- Yalniz istegi alan kabul edebilir.
create or replace function public.istek_kabul(p_kim uuid) returns void
language plpgsql security definer set search_path = '' as $$
declare k uuid := public.ic_ben();
begin
  update public.arkadasliklar set kabul = true, zaman = now()
  where a = least(k, p_kim) and b = greatest(k, p_kim) and isteyen = p_kim and not kabul;
  if not found then raise exception 'Bu istek artık yok.'; end if;
end $$;

-- Arkadasliktan cikarir, gelen istegi reddeder ya da gideni geri ceker.
create or replace function public.arkadas_sil(p_kim uuid) returns void
language plpgsql security definer set search_path = '' as $$
declare k uuid := public.ic_ben();
begin
  delete from public.arkadasliklar where a = least(k, p_kim) and b = greatest(k, p_kim);
end $$;

create or replace function public.engelle(p_kim uuid) returns void
language plpgsql security definer set search_path = '' as $$
declare k uuid := public.ic_ben();
begin
  if p_kim = k or not exists (select 1 from public.profiller where id = p_kim) then
    raise exception 'Bu oyuncu bulunamadı.';
  end if;
  perform public.ic_kilit(k, p_kim);
  delete from public.arkadasliklar where a = least(k, p_kim) and b = greatest(k, p_kim);
  insert into public.engeller (engelleyen, engellenen) values (k, p_kim) on conflict do nothing;
end $$;

create or replace function public.engel_kaldir(p_kim uuid) returns void
language plpgsql security definer set search_path = '' as $$
declare k uuid := public.ic_ben();
begin
  delete from public.engeller where engelleyen = k and engellenen = p_kim;
end $$;

-- Hesabi ve ona bagli her seyi siler.
create or replace function public.hesap_sil() returns void
language plpgsql security definer set search_path = '' as $$
begin
  if auth.uid() is null then raise exception 'Önce giriş yapman gerekiyor.'; end if;
  delete from auth.users where id = auth.uid();
end $$;

-- ---- izinler ------------------------------------------------------------------------------

do $$
declare i text;
begin
  foreach i in array array['ic_ben()', 'ic_kilit(uuid,uuid)', 'ic_avatar(uuid)', 'profil_olustur(text)', 'yokla(text)',
    'cevrimdisi()', 'istek_gonder(text)', 'istek_kabul(uuid)', 'arkadas_sil(uuid)', 'engelle(uuid)', 'engel_kaldir(uuid)', 'hesap_sil()']
  loop
    execute 'revoke all on function public.' || i || ' from public, anon, authenticated';
    if i not like 'ic\_%' then execute 'grant execute on function public.' || i || ' to authenticated'; end if;
  end loop;
end $$;
