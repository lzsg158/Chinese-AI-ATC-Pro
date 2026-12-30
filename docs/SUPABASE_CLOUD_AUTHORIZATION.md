# Supabase 云授权（登录 + 付费校验）

状态：2026-12-30 已核对实际项目并应用服务器迁移
`20261230141608_fix_profiles_authenticated_entitlement_read`。该项目的表和授权记录已存在，
但 Data API 缺少 authenticated 的 SELECT 权限（登录 HTTP 200、授权查询 HTTP 403）。
已修正权限并用实际数据库角色验证：本人读取、他人隔离、匿名/写入禁止、注册自动创建 free 记录均通过。
原账号授权保持不变。下面是新环境的初始化说明，不要在生产环境无故重建表。

随后发现 Windows 首次登录的本机镜像会话错误：离线服务对不存在的用户名返回
`InvalidCredentials`，镜像层误走密码恢复。修复为先尝试注册，只有明确账号已存在才恢复；
所有进入主界面的路径必须保留已通过的云授权和有效本机账号会话。

- 项目：`https://fuyfwrzkbjgqgliurhzk.supabase.co`（新加坡，免费计划）
- 客户端内嵌 anon key（公开 key，靠 RLS 保护数据；**绝不要把 service_role
  key 放进客户端或仓库**）
- 流程：邮箱+密码注册/登录（GoTrue）→ 查 `public.profiles.entitlement`
  （`pro` / `lifetime` 且未过期才放行）→ 本机镜像会话 → 进主界面
- 环境变量覆盖：`CHINESE_AI_ATC_SUPABASE_URL`、`CHINESE_AI_ATC_SUPABASE_ANON_KEY`。
  生产启动中 URL 为 `none` 或无效配置均拒绝进入，不再回退本机账号门；
  离线授权实现仅供明确注入的开发测试，不作为正式产品入口。
- 离线/服务器异常/返回无法识别：一律拒绝进入，不冒充已授权

## 一次性服务器设置（Supabase 控制台 → SQL Editor 粘贴运行）

```sql
-- 1) profiles 表：每个注册用户一行，默认免费
create table if not exists public.profiles (
  id uuid primary key references auth.users (id) on delete cascade,
  email text not null,
  entitlement text not null default 'free'
    check (entitlement in ('free', 'pro', 'lifetime')),
  entitlement_expires_at timestamptz,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);

-- 2) 行级安全：登录用户只能读自己那一行，不能改自己的 entitlement
alter table public.profiles enable row level security;
revoke all privileges on table public.profiles from PUBLIC, anon, authenticated;
grant select on table public.profiles to authenticated;

drop policy if exists "profiles_select_own" on public.profiles;
create policy "profiles_select_own"
  on public.profiles for select
  to authenticated
  using ((select auth.uid()) = id);
-- 故意不建 insert/update/delete 策略：anon/authenticated 都写不了，
-- 本项目经控制台管理员 SQL 修改授权，客户端无法给自己开付费。
-- 若未来使用服务端支付自动化，另行配置最小必要的服务角色权限。

-- 3) 注册自动建 profile 行
create or replace function public.handle_new_user()
returns trigger
language plpgsql
security definer set search_path = public
as $$
begin
  insert into public.profiles (id, email)
  values (new.id, new.email)
  on conflict (id) do nothing;
  return new;
end;
$$;

drop trigger if exists on_auth_user_created on auth.users;
create trigger on_auth_user_created
  after insert on auth.users
  for each row execute function public.handle_new_user();

-- 注册触发器不应作为 Data API RPC 暴露给普通用户。
revoke execute on function public.handle_new_user() from PUBLIC, anon, authenticated;

-- 4) 给已注册但没有 profile 的用户补行（重复运行安全）
insert into public.profiles (id, email)
select id, email from auth.users
on conflict (id) do nothing;
```

## 开通付费（手动，收款后执行）

```sql
-- 专业版一年
update public.profiles
set entitlement = 'pro',
    entitlement_expires_at = now() + interval '1 year',
    updated_at = now()
where email = '用户邮箱@example.com';

-- 终身版
update public.profiles
set entitlement = 'lifetime', entitlement_expires_at = null, updated_at = now()
where email = '用户邮箱@example.com';

-- 取消授权
update public.profiles
set entitlement = 'free', entitlement_expires_at = null, updated_at = now()
where email = '用户邮箱@example.com';
```

## 控制台另外两项设置

1. Authentication → Providers → Email：默认开启邮箱确认，注册后用户要点
   邮件链接才能登录（客户端已提示）。想免确认直接登录就关掉
   “Confirm email”，代价是假邮箱也能注册。
2. 免费计划项目闲置约一周会暂停，暂停期间所有用户登录失败（客户端报
   无法连接）。正式收费前应升级 Pro 或保持项目活跃。

## 安全边界（如实说明）

- anon key 公开没问题：RLS 保证每个用户只能读自己的授权行，且改不了。
- 客户端校验可被逆向绕过，这是所有桌面客户端授权的共同上限；真正的
  防破解需要把核心功能放到服务器。当前实现挡住普通未付费用户。
- 记住登录仍只在家庭模式保存（DPAPI），网吧模式不存。
