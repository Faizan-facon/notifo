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

## Resolve notifications by correlation ID

A server-to-server endpoint, for example to close an approval request in all inboxes once it has been decided. Publish the event with a `correlationId` and use the same value here.

```
POST /api/apps/{appId}/notifications/resolve
X-ApiKey: <app API key>
Content-Type: application/json
```

Authentication is the same as for `GET /api/apps/{appId}/users/{id}/notifications`: an API key of the app (header `X-ApiKey` or `ApiKey`, or `Authorization: ApiKey <key>`) or a user with the app role `Admin` or `Owner`. User API keys and user tokens of the `/api/me` endpoints are rejected with 403. An API key of another app is also rejected with 403. This check is specific to this endpoint: in upstream Notifo the role of an app API key is not bound to the app of the route.

Request:

```json
{
  "correlationId": "PO|PO-2026-00089|1",
  "userIds": ["u-101", "u-102"],
  "channel": "web"
}
```

| Property | Required | Meaning |
|----------|----------|---------|
| `correlationId` | Yes | Must match the published `correlationId` exactly. A blank value is rejected with 400. |
| `userIds` | No | Notifo user IDs. **Omitted or `null` means all users of the app.** An empty list resolves nothing. |
| `channel` | No | Recorded as the channel of the `firstSeen`, `firstConfirmed` and `firstDelivered` timestamps, like in `POST /api/me/notifications/handled`. |

Response (200):

```json
{ "updated": 2 }
```

`updated` is the number of notifications whose tracking state has changed. Unknown app: 404.

- Every matching, not deleted notification of the app is marked as seen (`firstSeen`, `isSeen`), confirmed (`firstConfirmed`, `isConfirmed`, whatever the confirm mode of the template is) and delivered (`firstDelivered`).
- Connected web clients receive the updated notification. No email, SMS or push message is sent.
- The call is idempotent: repeating it, or using an unknown `correlationId`, returns `{ "updated": 0 }`.
- At most 5000 matching notifications are handled per call, newest first. Calling it again does not reach older ones, so split very large audiences with `userIds`.
- Only notifications that already exist are resolved. A notification that is still scheduled (delayed or grouped publishing) is not affected.
- When events are grouped with a `groupKey`, the notification only keeps the `correlationId` of the last event.

The `correlationId` of a published event is stored with every user notification. No new migration is needed: the existing index on `(AppId, CorrelationId, ...)` covers the query for both Entity Framework and MongoDB.
