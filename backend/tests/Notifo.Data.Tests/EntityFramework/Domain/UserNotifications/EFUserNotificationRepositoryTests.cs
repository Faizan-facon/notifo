// ==========================================================================
//  Notifo.io
// ==========================================================================
//  Copyright (c) Sebastian Stehle
//  All rights reserved. Licensed under the MIT license.
// ==========================================================================

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NodaTime;
using Notifo.Domain;
using Notifo.Domain.UserNotifications;
using Notifo.EntityFramework.TestHelpers;
using Notifo.Shared;

namespace Notifo.EntityFramework.Domain.UserNotifications;

public abstract class EFUserNotificationRepositoryTests<TContext>(ISqlFixture<TContext> fixture) : UserNotificationRepositoryTests where TContext : DbContext
{
    protected override Task<IUserNotificationRepository> CreateSutAsync()
    {
        var sut = CreateSut(new UserNotificationsOptions { MaxItemsPerUser = 100 });

        return Task.FromResult<IUserNotificationRepository>(sut);
    }

    [Fact]
    public async Task Should_cleanup_notifications_after_retention_time()
    {
        // Other stores use a time to live index, therefore the cleanup is only implemented for entity framework.
        var sut = CreateSut(new UserNotificationsOptions { MaxItemsPerUser = 100, RetentionTime = TimeSpan.FromDays(20) });

        var oldNotification = CreateNotification(UserId1, Now.Minus(Duration.FromDays(40)));
        var newNotification = CreateNotification(UserId1, Now);

        await sut.InsertAsync(oldNotification);
        await sut.InsertAsync(newNotification);

        await sut.CleanupAsync(default);

        var result = await sut.QueryAsync(AppId, UserId1, new UserNotificationQuery { Take = 100 });

        Assert.Equal([newNotification.Id], result.Select(x => x.Id));
    }

    [Fact]
    public async Task Should_repair_seen_column_when_tracking()
    {
        var sut = CreateSut(new UserNotificationsOptions { MaxItemsPerUser = 100 });

        var notification = CreateNotification(UserId1, Now);

        await sut.InsertAsync(notification);
        await sut.TrackSeenAsync([new TrackingToken(notification.Id)], Now);

        await using (var dbContext = await fixture.DbContextFactory.CreateDbContextAsync())
        {
            var docId = EFUserNotificationEntity.CreateId(notification.Id);

            await dbContext.Set<EFUserNotificationEntity>().Where(x => x.DocId == docId)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.IsSeen, false));
        }

        var result = await sut.TrackSeenAsync([new TrackingToken(notification.Id)], Now);

        Assert.False(Assert.Single(result).Updated);
        Assert.Empty(await sut.QueryUnseenIdsAsync(AppId, UserId1, null, 100));
    }

    private EFUserNotificationRepository<TContext> CreateSut(UserNotificationsOptions options)
    {
        return new EFUserNotificationRepository<TContext>(fixture.DbContextFactory, Options.Create(options), SystemClock.Instance, A.Fake<ILogger<EFUserNotificationRepository<TContext>>>());
    }
}
