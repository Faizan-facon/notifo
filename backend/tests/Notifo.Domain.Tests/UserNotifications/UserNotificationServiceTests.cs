// ==========================================================================
//  Notifo.io
// ==========================================================================
//  Copyright (c) Sebastian Stehle
//  All rights reserved. Licensed under the MIT license.
// ==========================================================================

using Microsoft.Extensions.Logging;
using NodaTime;
using Notifo.Domain.Apps;
using Notifo.Domain.Channels;
using Notifo.Domain.Integrations;
using Notifo.Domain.Log;
using Notifo.Domain.UserEvents;
using Notifo.Domain.Users;
using Notifo.Infrastructure.Scheduling;
using Squidex.Messaging;

namespace Notifo.Domain.UserNotifications;

public class UserNotificationServiceTests
{
    private readonly IAppStore appStore = A.Fake<IAppStore>();
    private readonly IClock clock = A.Fake<IClock>();
    private readonly IScheduler<UserEventMessage> userEventQueue = A.Fake<IScheduler<UserEventMessage>>();
    private readonly IUserNotificationFactory userNotificationFactory = A.Fake<IUserNotificationFactory>();
    private readonly IUserNotificationStore userNotificationsStore = A.Fake<IUserNotificationStore>();
    private readonly IUserStore userStore = A.Fake<IUserStore>();
    private readonly Instant now = Instant.FromUtc(2020, 1, 1, 12, 0, 0);
    private readonly App app = new App("app", default);
    private readonly User user = new User("app", "user", default);
    private readonly UserNotificationService sut;

    public UserNotificationServiceTests()
    {
        A.CallTo(() => clock.GetCurrentInstant())
            .Returns(now);

        A.CallTo(() => appStore.GetCachedAsync(app.Id, A<CancellationToken>._))
            .Returns(app);

        A.CallTo(() => userStore.GetCachedAsync(app.Id, user.Id, A<CancellationToken>._))
            .Returns(user);

        sut = new UserNotificationService(
            Enumerable.Empty<ICommunicationChannel>(),
            appStore,
            A.Fake<ILogger<UserNotificationService>>(),
            A.Fake<ILogStore>(),
            A.Fake<IMessageBus>(),
            userEventQueue,
            userNotificationFactory,
            userNotificationsStore,
            userStore,
            clock);
    }

    [Fact]
    public async Task Should_use_previous_event_of_group_if_last_event_is_invalid()
    {
        var userEvent1 = CreateUserEvent();
        var userEvent2 = CreateUserEvent();

        var notification = new UserNotification
        {
            Id = Guid.NewGuid(),
            AppId = app.Id,
            UserId = user.Id,
            Formatting = new NotificationFormatting<string>
            {
                Subject = "Subject"
            }
        };

        A.CallTo(() => userNotificationFactory.Create(app, user, userEvent2, A<IEnumerable<UserEventMessage>>._))
            .Returns(null);

        A.CallTo(() => userNotificationFactory.Create(app, user, userEvent1, A<IEnumerable<UserEventMessage>>._))
            .Returns(notification);

        await sut.DistributeScheduledAsync(userEvent2, [userEvent1], false);

        A.CallTo(() => userNotificationsStore.InsertAsync(notification, A<CancellationToken>._))
            .MustHaveHappened();
    }

    [Fact]
    public async Task Should_track_failure_if_job_has_been_aborted()
    {
        var userEvent1 = CreateUserEvent();
        var userEvent2 = CreateUserEvent();

        await sut.HandleExceptionAsync([userEvent1, userEvent2], new InvalidOperationException());

        A.CallTo(() => userNotificationsStore.TrackAsync(userEvent1, A<DeliveryResult>.That.Matches(x => x.Status == DeliveryStatus.Failed), A<CancellationToken>._))
            .MustHaveHappened();

        A.CallTo(() => userNotificationsStore.TrackAsync(userEvent2, A<DeliveryResult>.That.Matches(x => x.Status == DeliveryStatus.Failed), A<CancellationToken>._))
            .MustHaveHappened();
    }

    [Fact]
    public async Task Should_prefer_event_scheduling_over_user_scheduling()
    {
        var scheduledUser = new User("app", "user", default)
        {
            Scheduling = new Scheduling { DelayInSeconds = 1000 }
        };

        var userEvent = CreateUserEvent();

        userEvent.Scheduling = new Scheduling { DelayInSeconds = 10 };

        A.CallTo(() => userStore.GetCachedAsync("app", "user", A<CancellationToken>._))
            .Returns(scheduledUser);

        await sut.DistributeAsync(userEvent);

        A.CallTo(() => userEventQueue.ScheduleGroupedAsync(userEvent.EventId, A<string>._, userEvent, now.Plus(Duration.FromSeconds(10)), true, A<CancellationToken>._))
            .MustHaveHappened();
    }

    [Fact]
    public async Task Should_use_user_scheduling_if_event_has_no_scheduling()
    {
        var scheduledUser = new User("app", "user", default)
        {
            Scheduling = new Scheduling { DelayInSeconds = 1000 }
        };

        var userEvent = CreateUserEvent();

        A.CallTo(() => userStore.GetCachedAsync("app", "user", A<CancellationToken>._))
            .Returns(scheduledUser);

        await sut.DistributeAsync(userEvent);

        A.CallTo(() => userEventQueue.ScheduleGroupedAsync(userEvent.EventId, A<string>._, userEvent, now.Plus(Duration.FromSeconds(1000)), true, A<CancellationToken>._))
            .MustHaveHappened();
    }

    [Fact]
    public async Task Should_resolve_notifications_by_correlation_and_notify_web_channel()
    {
        var webChannel = A.Fake<ICommunicationChannel>();
        A.CallTo(() => webChannel.Name).Returns(Providers.Web);

        var service = new UserNotificationService(
            [webChannel],
            appStore,
            A.Fake<ILogger<UserNotificationService>>(),
            A.Fake<ILogStore>(),
            A.Fake<IMessageBus>(),
            userEventQueue,
            userNotificationFactory,
            userNotificationsStore,
            userStore,
            clock);

        var id1 = Guid.NewGuid();
        var id2 = Guid.NewGuid();
        A.CallTo(() => userNotificationsStore.QueryIdsByCorrelationAsync("app", "PO|PO-1|1", A<IReadOnlyList<string>?>.That.Matches(x => x != null && x.SequenceEqual(new[] { "u-1", "u-2" })), 5000, A<CancellationToken>._))
            .Returns([id1, id2]);

        var configurationId = Guid.NewGuid();
        var updatedNotification = new UserNotification
        {
            Id = id1,
            AppId = app.Id,
            UserId = user.Id,
            CorrelationId = "PO|PO-1|1",
            Channels = new Dictionary<string, UserNotificationChannel>
            {
                [Providers.Web] = new UserNotificationChannel
                {
                    Setting = new ChannelSetting { Send = ChannelSend.Send },
                    Status = new Dictionary<Guid, ChannelSendInfo>
                    {
                        [configurationId] = new ChannelSendInfo { Configuration = [] }
                    }
                }
            }
        };
        var unchangedNotification = new UserNotification
        {
            Id = id2,
            AppId = app.Id,
            UserId = "user2",
            CorrelationId = "PO|PO-1|1",
            Channels = []
        };

        A.CallTo(() => userNotificationsStore.TrackResolvedAsync(A<TrackingToken[]>.That.Matches(t => t.Length == 2), A<CancellationToken>._))
            .Returns([(updatedNotification, true), (unchangedNotification, false)]);

        var updated = await service.ResolveByCorrelationAsync("app", "PO|PO-1|1", ["u-1", "u-2"], "web");

        Assert.Equal(1, updated);

        A.CallTo(() => webChannel.SendAsync(updatedNotification, A<ChannelContext>.That.Matches(c => c.IsUpdate && c.UserId == user.Id && c.ConfigurationId == configurationId), A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task Should_noop_when_correlation_id_has_no_matches_or_is_blank()
    {
        A.CallTo(() => userNotificationsStore.QueryIdsByCorrelationAsync("app", "missing-key", null, 5000, A<CancellationToken>._))
            .Returns([]);

        Assert.Equal(0, await sut.ResolveByCorrelationAsync("app", "   ", null));
        Assert.Equal(0, await sut.ResolveByCorrelationAsync("app", "missing-key", null));

        A.CallTo(() => userNotificationsStore.TrackResolvedAsync(A<TrackingToken[]>._, A<CancellationToken>._))
            .MustNotHaveHappened();
    }

    [Fact]
    public async Task Should_not_resolve_all_users_if_user_list_is_empty()
    {
        Assert.Equal(0, await sut.ResolveByCorrelationAsync("app", "PO|PO-1|1", []));
        Assert.Equal(0, await sut.ResolveByCorrelationAsync("app", "PO|PO-1|1", [string.Empty, " "]));

        A.CallTo(() => userNotificationsStore.QueryIdsByCorrelationAsync(A<string>._, A<string>._, A<IReadOnlyList<string>?>._, A<int>._, A<CancellationToken>._))
            .MustNotHaveHappened();
    }

    [Fact]
    public async Task Should_resolve_in_batches()
    {
        var ids = Enumerable.Range(0, 250).Select(_ => Guid.NewGuid()).ToList();

        A.CallTo(() => userNotificationsStore.QueryIdsByCorrelationAsync("app", "PO|PO-1|1", null, 5000, A<CancellationToken>._))
            .Returns(ids);

        await sut.ResolveByCorrelationAsync("app", "PO|PO-1|1", null);

        A.CallTo(() => userNotificationsStore.TrackResolvedAsync(A<TrackingToken[]>.That.Matches(x => x.Length == 100), A<CancellationToken>._))
            .MustHaveHappenedTwiceExactly();

        A.CallTo(() => userNotificationsStore.TrackResolvedAsync(A<TrackingToken[]>.That.Matches(x => x.Length == 50), A<CancellationToken>._))
            .MustHaveHappenedOnceExactly();
    }

    private static UserEventMessage CreateUserEvent()
    {
        return new UserEventMessage
        {
            AppId = "app",
            EventId = Guid.NewGuid().ToString(),
            Formatting = new NotificationFormatting<Infrastructure.Texts.LocalizedText>
            {
                Subject = new Infrastructure.Texts.LocalizedText
                {
                    ["en"] = "Subject"
                }
            },
            Topic = "topic",
            UserId = "user"
        };
    }
}
