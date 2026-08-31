using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// <c>TCPNetworkStructure.md</c> §16.2가 요구하는 <see cref="MessageDispatcher"/> 케이스입니다.
/// </summary>
public sealed class MessageDispatcherTests
{
    private MessageDispatcher _dispatcher;

    [SetUp]
    public void SetUp() => _dispatcher = new MessageDispatcher();

    /// <summary>
    /// <c>IMessagePublisher</c>는 internal이고 <see cref="MessageDispatcher"/>가 명시적으로
    /// 구현합니다 — 문서(§8.1)가 "Publish를 기능 코드에 노출하지 않는다"고 정한 설계라,
    /// 테스트를 위해 가시성을 넓히지 않고 리플렉션으로 호출합니다.
    /// </summary>
    private void Publish(INetworkMessage message)
    {
        MethodInfo publish = typeof(MessageDispatcher).GetMethod(
            "IMessagePublisher.Publish",
            BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(publish, "IMessagePublisher.Publish를 찾지 못했다.");

        try
        {
            publish.Invoke(_dispatcher, new object[] { message });
        }
        catch (TargetInvocationException exception)
        {
            throw exception.InnerException ?? exception;
        }
    }

    [Test]
    public void 타입별로_해당_handler만_호출된다()
    {
        int loginCalls = 0;
        int hostCalls = 0;

        _dispatcher.Subscribe<LoginResponse>(_ => loginCalls++);
        _dispatcher.Subscribe<HostChangedNotification>(_ => hostCalls++);

        Publish(new LoginResponse(PacketResultCode.Success, 1UL));

        Assert.AreEqual(1, loginCalls);
        Assert.AreEqual(0, hostCalls, "다른 타입의 handler가 호출되었다.");
    }

    [Test]
    public void 구독을_해제하면_더_이상_호출되지_않는다()
    {
        int calls = 0;
        IDisposable subscription = _dispatcher.Subscribe<LoginResponse>(_ => calls++);

        Publish(new LoginResponse(PacketResultCode.Success, 1UL));
        subscription.Dispose();
        Publish(new LoginResponse(PacketResultCode.Success, 1UL));

        Assert.AreEqual(1, calls);
    }

    [Test]
    public void 같은_타입에_여러_번_구독하면_모두_호출된다()
    {
        List<string> order = new List<string>();
        _dispatcher.Subscribe<LoginResponse>(_ => order.Add("첫째"));
        _dispatcher.Subscribe<LoginResponse>(_ => order.Add("둘째"));

        Publish(new LoginResponse(PacketResultCode.Success, 1UL));

        CollectionAssert.AreEqual(new[] { "첫째", "둘째" }, order);
    }

    [Test]
    public void dispatch_도중_구독을_해제해도_안전하다()
    {
        // 스냅샷으로 순회하지 않으면 여기서 컬렉션 변경 예외가 난다.
        int secondCalls = 0;
        IDisposable second = null;

        _dispatcher.Subscribe<LoginResponse>(_ => second.Dispose());
        second = _dispatcher.Subscribe<LoginResponse>(_ => secondCalls++);

        Assert.DoesNotThrow(() => Publish(new LoginResponse(PacketResultCode.Success, 1UL)));

        // 이번 발행에서는 스냅샷에 남아 있어 호출되지만, 다음 발행부터는 빠진다.
        Publish(new LoginResponse(PacketResultCode.Success, 1UL));
        Assert.AreEqual(1, secondCalls);
    }

    [Test]
    public void dispatch_도중_새로_구독해도_안전하다()
    {
        int lateCalls = 0;

        _dispatcher.Subscribe<LoginResponse>(_ =>
            _dispatcher.Subscribe<LoginResponse>(__ => lateCalls++));

        Assert.DoesNotThrow(() => Publish(new LoginResponse(PacketResultCode.Success, 1UL)));
        Assert.AreEqual(0, lateCalls, "발행 중에 추가된 구독이 그 발행에서 호출되었다.");

        Publish(new LoginResponse(PacketResultCode.Success, 1UL));
        Assert.GreaterOrEqual(lateCalls, 1);
    }

    [Test]
    public void 한_handler가_예외를_던져도_다음_handler는_호출된다()
    {
        // 예외는 삼키지 않고 로그로 남긴다. 테스트가 그 로그 때문에 실패하지 않도록 기대를 등록한다.
        LogAssert.Expect(LogType.Exception, "InvalidOperationException: 일부러 던진 예외");

        bool secondCalled = false;
        _dispatcher.Subscribe<LoginResponse>(_ => throw new InvalidOperationException("일부러 던진 예외"));
        _dispatcher.Subscribe<LoginResponse>(_ => secondCalled = true);

        Publish(new LoginResponse(PacketResultCode.Success, 1UL));

        Assert.IsTrue(secondCalled, "앞 handler의 예외가 뒤 handler를 막았다.");
    }

    [Test]
    public void 파괴된_소유자의_구독은_경고와_함께_자동_해제된다()
    {
        // 문서 §8.1은 "가짜 null에 기대지 말라"고 하지만 안전망은 남겨 두었다.
        // 대신 조용히 넘어가지 않고 경고를 남겨, 해제를 잊은 자리가 드러나게 한다.
        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("자동 해제"));

        GameObject owner = new GameObject("구독자");
        int calls = 0;
        _dispatcher.Subscribe<LoginResponse>(owner, _ => calls++);

        UnityEngine.Object.DestroyImmediate(owner);
        Publish(new LoginResponse(PacketResultCode.Success, 1UL));

        Assert.AreEqual(0, calls, "파괴된 소유자의 handler가 호출되었다.");

        // 두 번째 발행에서는 이미 제거되어 경고도 나오지 않아야 한다.
        Publish(new LoginResponse(PacketResultCode.Success, 1UL));
        Assert.AreEqual(0, calls);
    }

    [Test]
    public void 구독자가_없는_타입을_발행해도_예외가_없다()
    {
        Assert.DoesNotThrow(() => Publish(new GameStartNotification(1u, 2u, 3)));
    }

    [Test]
    public void CompositeSubscription은_한꺼번에_해제한다()
    {
        int calls = 0;
        CompositeSubscription subscriptions = new CompositeSubscription();
        subscriptions.Add(_dispatcher.Subscribe<LoginResponse>(_ => calls++));
        subscriptions.Add(_dispatcher.Subscribe<LoginResponse>(_ => calls++));

        Publish(new LoginResponse(PacketResultCode.Success, 1UL));
        Assert.AreEqual(2, calls);

        subscriptions.Dispose();
        Publish(new LoginResponse(PacketResultCode.Success, 1UL));
        Assert.AreEqual(2, calls, "Dispose 후에도 호출되었다.");
    }

    [Test]
    public void 해제된_뒤_추가하면_즉시_해제된다()
    {
        int calls = 0;
        CompositeSubscription subscriptions = new CompositeSubscription();
        subscriptions.Dispose();

        subscriptions.Add(_dispatcher.Subscribe<LoginResponse>(_ => calls++));
        Publish(new LoginResponse(PacketResultCode.Success, 1UL));

        Assert.AreEqual(0, calls);
    }
}
