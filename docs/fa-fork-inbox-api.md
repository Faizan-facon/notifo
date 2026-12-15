# Inbox API (FinancialsAce fork)

Three additions to the end user API. All of them use the user API key (header `X-ApiKey`) or a user token with the `AppUser` role, and only work on the notifications of the current user.

## Category

The category of a notification is, in this order:

1. The `category` string in the event `data`, when `data` is a JSON object, for example `{"app":"financialsace","category":"stock","priority":"normal"}`.
2. The `category` entry of the event `properties`.
3. `general`.

Categories are trimmed, lower cased, stripped of control characters and limited to 400 characters. The category is computed once, when the notification is stored.

This is not the same rule as for the APNs `thread-id` of mobile push, which only reads `data` and also removes all characters outside `a-z 0-9 . _ -`.

## Filter the list by category

```
GET /api/me/notifications?category=stock
```

`category` is optional, a single value and case insensitive. `category=general` also matches notifications without a category. The other query parameters work as before, and `total` respects the filter.

## Counts

```
GET /api/me/notifications/counts
```

```json
{
  "total": 4,
  "unseen": 3,
  "categories": [
    { "category": "general", "total": 1, "unseen": 1 },
    { "category": "stock", "total": 3, "unseen": 2 }
  ]
}
```

Only notifications that are not deleted are counted. A notification is unseen when it has no `firstSeen` timestamp, the same rule as `isSeen` in the list. Categories are sorted by name, and categories without notifications are not listed.

## Mark all as seen

```
POST /api/me/notifications/seen-all
```

```json
{ "category": "stock", "channel": "web" }
```

```json
{ "updated": 2 }
```

Both properties are optional and can be `null`, but the request needs a JSON body (at least `{}`).

- `category`: only marks this category. `general` includes notifications without a category.
- `channel`: the channel over which the notifications have been seen, like in `POST /api/me/notifications/handled`.

The notifications are tracked like with `POST /api/me/notifications/handled`, so channel status and connected clients are updated. At most 5000 notifications are marked per call, newest first. Call it again while `updated` is 5000.

## Existing data

The migration `AddUserNotificationCategoryAndSeen` adds the columns `Category` and `IsSeen` to `UserNotifications` and fills them for existing rows:

| Database | Backfill |
|----------|----------|
| Postgres | Full. Rows with unreadable JSON stay unseen and `general`. |
| SQL Server | Best effort: only spaces are trimmed from categories. |
| MySQL | None. Existing notifications count as `general` and unseen, even when they have been seen, until `seen-all` or another tracking call touches them. |
| MongoDB | None. Existing notifications count as `general`. Seen state is already correct. |
