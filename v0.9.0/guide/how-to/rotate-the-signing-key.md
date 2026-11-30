---
url: /saas-starter/v0.9.0/guide/how-to/rotate-the-signing-key.md
---
# Change the JWT signing key

::: tip One page for every option
This page covers every choice of `--Persistence`, `--Auth`, `--IncludeTests` and `--Aspire`.
A label says which options a part is for; the copy in your app's `docs/` folder has only yours.
`ApiHost` stands for your app's name.
:::

`Jwt:SigningKey` signs the access tokens. Change it if it may have leaked, or on a schedule.

1. Generate a new key: `openssl rand -base64 48`.
2. Set it where the app reads it (`Jwt__SigningKey`, or `JWT_SIGNING_KEY` in `deploy/.env`), and
   restart every instance.

Access tokens signed with the old key stop working at once. Refresh tokens don't depend on the
key (they're random values, stored hashed), so signed-in users' browsers get a 401, refresh, and
carry on without noticing.

## If the key leaked

Someone with the key could have made their own access tokens. Changing the key stops those at
once. To also sign everyone out, delete the stored refresh tokens:

::: info Marten

```sql
DELETE FROM mt_doc_refreshtoken;
```

:::

::: info EF Core

```sql
DELETE FROM "RefreshTokens";
```

:::

Everyone then logs in again. Their passwords are unaffected: the key never touches them.
