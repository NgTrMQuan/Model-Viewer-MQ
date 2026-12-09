-- MK Model Viewer — hàng đợi chuyển đổi file Inventor (chạy 1 lần trong SQL Editor, sau setup.sql)

-- 1) Máy trạm chuyển đổi (worker): tài khoản nào được phép xử lý hàng đợi
create table if not exists public.workers (user_id uuid primary key references auth.users on delete cascade, note text);
alter table public.workers enable row level security;
create or replace function public.is_worker() returns boolean language sql stable security definer set search_path = public as
$$ select exists(select 1 from public.workers where user_id = auth.uid()) $$;
grant execute on function public.is_worker() to authenticated;
grant select on public.workers to authenticated;
drop policy if exists "workers_self" on public.workers;
create policy "workers_self" on public.workers for select to authenticated using (user_id = auth.uid());

-- 2) Bảng công việc
create table if not exists public.jobs (
  id          uuid primary key default gen_random_uuid(),
  user_id     uuid not null default auth.uid() references auth.users on delete cascade,
  name        text not null,
  main        text,                       -- file chính (.iam/.ipt) trong gói, nếu biết
  src_path    text not null,              -- đường dẫn trong bucket 'uploads'
  size        bigint,
  status      text not null default 'queued' check (status in ('queued','processing','done','error')),
  message     text,
  model_id    uuid,
  worker      text,
  created_at  timestamptz not null default now(),
  updated_at  timestamptz not null default now()
);
create index if not exists jobs_status_idx on public.jobs(status, created_at);
alter table public.jobs enable row level security;
grant select, insert, update, delete on public.jobs to authenticated;
drop policy if exists "jobs_select" on public.jobs;
drop policy if exists "jobs_insert" on public.jobs;
drop policy if exists "jobs_update_worker" on public.jobs;
drop policy if exists "jobs_delete" on public.jobs;
create policy "jobs_select" on public.jobs for select to authenticated using (user_id = auth.uid() or public.is_worker());
create policy "jobs_insert" on public.jobs for insert to authenticated with check (user_id = auth.uid() and status = 'queued');
create policy "jobs_update_worker" on public.jobs for update to authenticated using (public.is_worker()) with check (public.is_worker());
create policy "jobs_delete" on public.jobs for delete to authenticated using (user_id = auth.uid() and status <> 'processing');

-- Nhận việc: khoá 1 job đang chờ cho máy trạm (an toàn khi có nhiều máy trạm)
create or replace function public.claim_job(worker_name text) returns setof public.jobs language plpgsql security definer set search_path = public as $$
begin
  if not public.is_worker() then raise exception 'not a worker'; end if;
  -- job kẹt 'processing' quá 30 phút → trả về hàng đợi
  update public.jobs set status = 'queued', worker = null where status = 'processing' and updated_at < now() - interval '30 minutes';
  return query
  update public.jobs set status = 'processing', worker = worker_name, updated_at = now(), message = null
  where id = (select id from public.jobs where status = 'queued' order by created_at for update skip locked limit 1)
  returning *;
end $$;
revoke all on function public.claim_job(text) from public, anon;
grant execute on function public.claim_job(text) to authenticated;

-- 3) Bucket chứa file Inventor gốc người dùng tải lên
insert into storage.buckets (id, name, public, file_size_limit) values ('uploads', 'uploads', false, 52428800) on conflict (id) do nothing;
drop policy if exists "uploads_insert_own" on storage.objects;
drop policy if exists "uploads_read" on storage.objects;
drop policy if exists "uploads_delete" on storage.objects;
create policy "uploads_insert_own" on storage.objects for insert to authenticated
  with check (bucket_id = 'uploads' and (storage.foldername(name))[1] = auth.uid()::text);
create policy "uploads_read" on storage.objects for select to authenticated
  using (bucket_id = 'uploads' and ((storage.foldername(name))[1] = auth.uid()::text or public.is_worker()));
create policy "uploads_delete" on storage.objects for delete to authenticated
  using (bucket_id = 'uploads' and ((storage.foldername(name))[1] = auth.uid()::text or public.is_worker()));

-- 4) Máy trạm được ghi kết quả vào Thư viện của người gửi
drop policy if exists "models_insert_worker" on public.models;
create policy "models_insert_worker" on public.models for insert to authenticated with check (public.is_worker());
drop policy if exists "models_files_insert_worker" on storage.objects;
create policy "models_files_insert_worker" on storage.objects for insert to authenticated
  with check (bucket_id = 'models' and public.is_worker());

-- 5) Đăng ký máy trạm: thay email bằng tài khoản dùng để đăng nhập MK Converter
-- insert into public.workers(user_id, note) select id, 'May tram chinh' from auth.users where email = 'email-cua-ban@gmail.com' on conflict do nothing;
