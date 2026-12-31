-- kurulum.sql'in kurallarini dener. Uc sahte kullanici acar, sonunda HER SEYI geri alir.
-- Supabase SQL Editor'de de calisir. Sorun yoksa "HEPSI GECTI" hatasiyla biter:
-- hata vermesi bilerektir, boylece islem geri alinir ve hicbir sey kaydedilmez.
do $$
declare
  a uuid := gen_random_uuid(); b uuid := gen_random_uuid(); c uuid := gen_random_uuid();
  ek text := substr(md5(random()::text), 1, 8); j jsonb; t text; n int := 0;
  ada text := 'a_' || ek; adb text := 'b_' || ek; adc text := 'c_' || ek;
begin
  insert into auth.users (id, raw_user_meta_data) values
    (a, '{"avatar_url":"https://cdn.discordapp.com/avatars/1/abc.png"}'),
    (b, '{"avatar_url":"https://kotu.example/izle.png"}'), (c, '{}');

  -- giris yok
  set local role anon;
  begin perform public.yokla(); raise exception 'X'; exception when insufficient_privilege then n := n + 1; end;
  begin perform 1 from public.profiller; raise exception 'X'; exception when insufficient_privilege then n := n + 1; end;

  -- giris var, ad yok
  set local role authenticated;
  perform set_config('request.jwt.claims', json_build_object('sub', a, 'role', 'authenticated')::text, true);
  begin perform 1 from public.profiller; raise exception 'X'; exception when insufficient_privilege then n := n + 1; end;
  begin insert into public.arkadasliklar values (a, b, a, true); raise exception 'X'; exception when insufficient_privilege then n := n + 1; end;
  begin update public.profiller set ad = 'x'; raise exception 'X'; exception when insufficient_privilege then n := n + 1; end;
  begin perform public.ic_avatar(b); raise exception 'X'; exception when insufficient_privilege then n := n + 1; end;
  assert public.yokla() = '{"ben": null}', 'adsiz yoklama';
  begin perform public.istek_gonder(adb); raise exception 'X'; exception when raise_exception then get stacked diagnostics t = message_text; assert t like 'Önce bir kullanıcı%', t; end;
  begin perform public.profil_olustur('Kötü Ad!'); raise exception 'X'; exception when raise_exception then get stacked diagnostics t = message_text; assert t like 'Kullanıcı adı 3-20%', t; end;
  perform public.profil_olustur('  ' || upper(ada));
  begin perform public.profil_olustur('baska'); raise exception 'X'; exception when raise_exception then get stacked diagnostics t = message_text; assert t like '%zaten var%', t; end;
  j := public.yokla('sessiz-konak');
  assert j #>> '{ben,ad}' = ada and j #>> '{ben,avatar}' like 'https://cdn.discordapp.com/%', 'kendi profili';

  perform set_config('request.jwt.claims', json_build_object('sub', b)::text, true);
  begin perform public.profil_olustur(ada); raise exception 'X'; exception when raise_exception then get stacked diagnostics t = message_text; assert t like '%alınmış%', t; end;
  perform public.profil_olustur(adb);
  assert public.yokla() #>> '{ben,avatar}' is null, 'yabanci avatar adresi elenmeli';
  perform set_config('request.jwt.claims', json_build_object('sub', c)::text, true);
  perform public.profil_olustur(adc);

  -- istek: a -> b
  perform set_config('request.jwt.claims', json_build_object('sub', a)::text, true);
  begin perform public.istek_gonder(ada); raise exception 'X'; exception when raise_exception then get stacked diagnostics t = message_text; assert t like 'Kendini%', t; end;
  begin perform public.istek_gonder('yok_' || ek); raise exception 'X'; exception when raise_exception then get stacked diagnostics t = message_text; assert t like '%bulunamadı%', t; end;
  assert public.istek_gonder(upper(adb)) = 'gonderildi', 'istek';
  begin perform public.istek_gonder(adb); raise exception 'X'; exception when raise_exception then get stacked diagnostics t = message_text; assert t like '%zaten istek%', t; end;
  begin perform public.istek_kabul(b); raise exception 'X'; exception when raise_exception then get stacked diagnostics t = message_text; assert t like '%artık yok%', 'kendi istegini kabul edemez: ' || t; end;
  j := public.yokla('sessiz-konak');
  assert jsonb_array_length(j -> 'giden') = 1 and jsonb_array_length(j -> 'arkadaslar') = 0, 'giden istek';
  assert not (j -> 'giden' -> 0) ? 'cevrimici', 'kabul edilmeden durum gorunmemeli';

  -- c araya giremez, kimseyi goremez
  perform set_config('request.jwt.claims', json_build_object('sub', c)::text, true);
  begin perform public.istek_kabul(a); raise exception 'X'; exception when raise_exception then get stacked diagnostics t = message_text; assert t like '%artık yok%', t; end;
  j := public.yokla();
  assert j -> 'arkadaslar' = '[]' and j -> 'gelen' = '[]' and j -> 'giden' = '[]', 'c kimseyi gormemeli';

  -- b kabul eder
  perform set_config('request.jwt.claims', json_build_object('sub', b)::text, true);
  j := public.yokla();
  assert j #>> '{gelen,0,ad}' = ada and not (j -> 'gelen' -> 0) ? 'oyun', 'gelen istek';
  perform public.istek_kabul(a);
  j := public.yokla('Gecersiz Oyun <b>');
  assert j #>> '{arkadaslar,0,oyun}' = 'sessiz-konak' and (j #>> '{arkadaslar,0,cevrimici}')::boolean, 'arkadasin oyunu gorunmeli';
  begin perform public.istek_gonder(ada); raise exception 'X'; exception when raise_exception then get stacked diagnostics t = message_text; assert t like '%zaten arkadaşın%', t; end;

  perform set_config('request.jwt.claims', json_build_object('sub', a)::text, true);
  assert public.yokla() #>> '{arkadaslar,0,oyun}' is null, 'gecersiz oyun adi elenmeli';
  perform public.cevrimdisi();
  perform set_config('request.jwt.claims', json_build_object('sub', b)::text, true);
  assert not (public.yokla() #>> '{arkadaslar,0,cevrimici}')::boolean, 'cevrimdisi';

  -- b engeller: arkadaslik biter, a yeniden ekleyemez, engellendigini anlamaz
  perform public.engelle(a);
  j := public.yokla();
  assert j -> 'arkadaslar' = '[]' and j #>> '{engelli,0,ad}' = ada, 'engel';
  begin perform public.istek_gonder(ada); raise exception 'X'; exception when raise_exception then get stacked diagnostics t = message_text; assert t like '%engelledin%', t; end;
  perform set_config('request.jwt.claims', json_build_object('sub', a)::text, true);
  begin perform public.istek_gonder(adb); raise exception 'X'; exception when raise_exception then get stacked diagnostics t = message_text; assert t = 'Bu adda bir oyuncu bulunamadı.', t; end;
  perform public.engel_kaldir(b);  -- baskasinin engelini kaldiramaz
  begin perform public.istek_gonder(adb); raise exception 'X'; exception when raise_exception then get stacked diagnostics t = message_text; assert t = 'Bu adda bir oyuncu bulunamadı.', t; end;

  -- engel kalkinca karsilikli istek dogrudan arkadaslik olur
  perform set_config('request.jwt.claims', json_build_object('sub', b)::text, true);
  perform public.engel_kaldir(a);
  assert public.istek_gonder(ada) = 'gonderildi', 'yeniden istek';
  perform set_config('request.jwt.claims', json_build_object('sub', a)::text, true);
  assert public.istek_gonder(adb) = 'eklendi', 'karsilikli istek';

  -- hesap silinince her sey gider, digerleri kalir
  perform public.hesap_sil();
  perform set_config('request.jwt.claims', json_build_object('sub', b)::text, true);
  assert public.yokla() -> 'arkadaslar' = '[]', 'silinen arkadas';
  reset role;
  assert not exists (select 1 from auth.users where id = a) and not exists (select 1 from public.profiller where id = a), 'hesap silinmeli';
  assert exists (select 1 from public.profiller where id = b), 'baskasi silinmemeli';
  assert n = 6, 'izin denemeleri: ' || n;
  raise exception 'HEPSI GECTI (islem geri alindi, hicbir sey kaydedilmedi)';
end $$;
