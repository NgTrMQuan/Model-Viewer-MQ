-- MK Model Viewer — cấu hình Supabase (chạy 1 lần trong SQL Editor)
-- Bảng thư viện mô hình: mỗi người chỉ thấy/sửa/xoá dữ liệu của chính mình (Row Level Security)
create table if not exists public.models (
  id          uuid primary key default gen_random_uuid(),
  user_id     uuid not null default auth.uid() references auth.users on delete cascade,
  name        text not null,
  path        text not null,
  size        bigint,
  parts       int,
  created_at  timestamptz not null default now()
);
alter table public.models enable row level security;
grant usage on schema public to authenticated;
grant select, insert, update, delete on public.models to authenticated;
drop policy if exists "models_select_own" on public.models;
drop policy if exists "models_insert_own" on public.models;
drop policy if exists "models_update_own" on public.models;
drop policy if exists "models_delete_own" on public.models;
create policy "models_select_own" on public.models for select using (auth.uid() = user_id);
create policy "models_insert_own" on public.models for insert with check (auth.uid() = user_id);
create policy "models_update_own" on public.models for update using (auth.uid() = user_id);
create policy "models_delete_own" on public.models for delete using (auth.uid() = user_id);

-- Kho file riêng tư "models", giới hạn 50 MB/file (mức tối đa gói Free)
insert into storage.buckets (id, name, public, file_size_limit)
values ('models', 'models', false, 52428800)
on conflict (id) do nothing;

-- File nằm trong thư mục <user id>/... ; chỉ chủ sở hữu được đọc/ghi/xoá
drop policy if exists "models_files_read_own"   on storage.objects;
drop policy if exists "models_files_insert_own" on storage.objects;
drop policy if exists "models_files_delete_own" on storage.objects;
create policy "models_files_read_own" on storage.objects for select
  using (bucket_id = 'models' and (storage.foldername(name))[1] = auth.uid()::text);
create policy "models_files_insert_own" on storage.objects for insert
  with check (bucket_id = 'models' and (storage.foldername(name))[1] = auth.uid()::text);
create policy "models_files_delete_own" on storage.objects for delete
  using (bucket_id = 'models' and (storage.foldername(name))[1] = auth.uid()::text);
