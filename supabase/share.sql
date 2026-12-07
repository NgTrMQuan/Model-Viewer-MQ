-- MK Model Viewer — chia sẻ mô hình + bình luận (chạy 1 lần trong SQL Editor, sau setup.sql)
alter table public.models add column if not exists share_id uuid unique;

-- Hàm kiểm tra chạy với quyền chủ sở hữu (security definer) để không lộ danh sách mô hình
create or replace function public.get_shared_model(sid uuid)
returns setof public.models language sql stable security definer set search_path = public as
$$ select * from public.models where share_id = sid $$;
create or replace function public.share_exists(sid uuid)
returns boolean language sql stable security definer set search_path = public as
$$ select exists(select 1 from public.models where share_id = sid) $$;
create or replace function public.share_owner(sid uuid)
returns uuid language sql stable security definer set search_path = public as
$$ select user_id from public.models where share_id = sid limit 1 $$;
create or replace function public.is_shared_path(p text)
returns boolean language sql stable security definer set search_path = public as
$$ select exists(select 1 from public.models where path = p and share_id is not null) $$;
revoke all on function public.get_shared_model(uuid), public.share_exists(uuid), public.share_owner(uuid), public.is_shared_path(text) from public, anon;
grant execute on function public.get_shared_model(uuid), public.share_exists(uuid), public.share_owner(uuid), public.is_shared_path(text) to authenticated;

-- Người đã đăng nhập được đọc file của mô hình đang được chia sẻ
drop policy if exists "models_files_read_shared" on storage.objects;
create policy "models_files_read_shared" on storage.objects for select to authenticated
  using (bucket_id = 'models' and public.is_shared_path(name));

-- Bình luận
create table if not exists public.comments (
  id         uuid primary key default gen_random_uuid(),
  share_id   uuid not null,
  user_id    uuid not null default auth.uid() references auth.users on delete cascade,
  author     text,
  body       text not null check (char_length(body) between 1 and 2000),
  part       text,
  created_at timestamptz not null default now()
);
create index if not exists comments_share_idx on public.comments(share_id, created_at);
alter table public.comments enable row level security;
grant select, insert, delete on public.comments to authenticated;
drop policy if exists "comments_select" on public.comments;
drop policy if exists "comments_insert" on public.comments;
drop policy if exists "comments_delete" on public.comments;
create policy "comments_select" on public.comments for select to authenticated
  using (public.share_exists(share_id));
create policy "comments_insert" on public.comments for insert to authenticated
  with check (user_id = auth.uid() and public.share_exists(share_id));
create policy "comments_delete" on public.comments for delete to authenticated
  using (user_id = auth.uid() or public.share_owner(share_id) = auth.uid());
