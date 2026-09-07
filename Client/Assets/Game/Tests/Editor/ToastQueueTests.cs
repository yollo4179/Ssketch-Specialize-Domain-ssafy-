using System.Collections.Generic;
using NUnit.Framework;

/// <summary>
/// CLI-009 Toast Queue·병합 검증입니다.
///
/// 여기서 확인하는 것은 결국 하나입니다 — <b>경보가 유실되지 않는가.</b>
/// 예전 <c>AlarmToast</c>는 문자열 하나를 덮어썼기 때문에 밤에 침입이 겹치면 앞 경보가
/// 읽히기 전에 사라졌고, 그게 요구사항 명세가 적어 둔 위험이었습니다.
/// </summary>
public sealed class ToastQueueTests
{
    private static readonly List<ToastMessage> Buffer = new List<ToastMessage>();

    private static List<ToastMessage> Visible(ToastQueue queue)
    {
        queue.CollectVisible(Buffer);
        return Buffer;
    }

    [Test]
    public void 서로_다른_경보는_겹치지_않고_모두_남는다()
    {
        ToastQueue queue = new ToastQueue();

        queue.Enqueue("a", "A의 집에 침입", 3f, 0f);
        queue.Enqueue("b", "B의 집에 침입", 3f, 0f);

        Assert.AreEqual(2, Visible(queue).Count, "덮어쓰지 않고 두 줄이 함께 보여야 합니다.");
    }

    [Test]
    public void 같은_키의_경보는_한_줄로_합쳐진다()
    {
        ToastQueue queue = new ToastQueue();

        queue.Enqueue("a", "A의 집에 침입", 3f, 0f);
        queue.Enqueue("a", "A의 집에 침입", 3f, 0.5f);
        queue.Enqueue("a", "A의 집에 침입", 3f, 1.0f);

        List<ToastMessage> visible = Visible(queue);
        Assert.AreEqual(1, visible.Count);
        Assert.AreEqual(3, visible[0].RepeatCount);
        StringAssert.Contains("(3회)", visible[0].DisplayText);
    }

    [Test]
    public void 병합되면_남은_시간이_다시_채워진다()
    {
        ToastQueue queue = new ToastQueue();

        queue.Enqueue("a", "A의 집에 침입", 3f, 0f);

        // 2.9초 시점에 같은 경보가 또 왔습니다. 0.1초 뒤에 사라지면 방금 일어난 일을
        // 읽을 수 없습니다.
        queue.Enqueue("a", "A의 집에 침입", 3f, 2.9f);
        queue.Tick(3.5f);

        Assert.AreEqual(1, Visible(queue).Count);
    }

    [Test]
    public void 병합키가_없으면_합치지_않는다()
    {
        ToastQueue queue = new ToastQueue();

        queue.Enqueue(null, "같은 문장", 3f, 0f);
        queue.Enqueue(null, "같은 문장", 3f, 0f);

        Assert.AreEqual(2, Visible(queue).Count);
    }

    [Test]
    public void 시간이_지나면_사라진다()
    {
        ToastQueue queue = new ToastQueue();

        queue.Enqueue("a", "경보", 3f, 0f);
        queue.Tick(2.9f);
        Assert.AreEqual(1, Visible(queue).Count);

        queue.Tick(3.01f);
        Assert.AreEqual(0, Visible(queue).Count);
    }

    [Test]
    public void 동시_표시_한도를_넘으면_대기했다가_자리를_이어받는다()
    {
        ToastQueue queue = new ToastQueue();

        for (int i = 0; i < ToastQueue.MaxVisible + 2; i++)
        {
            queue.Enqueue("k" + i, "경보 " + i, 3f, 0f);
        }

        Assert.AreEqual(ToastQueue.MaxVisible, Visible(queue).Count, "한 번에 보이는 줄 수는 제한됩니다.");
        Assert.AreEqual(ToastQueue.MaxVisible + 2, queue.Count, "대기 중인 것도 버려지지 않습니다.");

        // 앞의 셋이 만료되면 대기하던 둘이 올라옵니다 — 유실이 아니라 순차 표시입니다.
        queue.Tick(3.01f);
        Assert.AreEqual(2, Visible(queue).Count);
    }

    [Test]
    public void 대기열_상한을_넘으면_가장_오래된_대기항목부터_버린다()
    {
        ToastQueue queue = new ToastQueue();

        for (int i = 0; i < ToastQueue.MaxPending + 5; i++)
        {
            queue.Enqueue("k" + i, "경보 " + i, 3f, 0f);
        }

        Assert.LessOrEqual(queue.Count, ToastQueue.MaxPending,
            "무한히 쌓이면 페이즈가 끝난 뒤에도 옛 경보가 계속 나옵니다.");

        // 표시 중인 줄은 읽는 중이므로 버리지 않습니다.
        Assert.AreEqual(ToastQueue.MaxVisible, Visible(queue).Count);
    }

    [Test]
    public void 빈_문장이나_0초는_넣지_않는다()
    {
        ToastQueue queue = new ToastQueue();

        queue.Enqueue("a", string.Empty, 3f, 0f);
        queue.Enqueue("b", null, 3f, 0f);
        queue.Enqueue("c", "경보", 0f, 0f);

        Assert.AreEqual(0, queue.Count);
    }

    [Test]
    public void 병합되면_표시시간은_긴_쪽을_따른다()
    {
        ToastQueue queue = new ToastQueue();

        queue.Enqueue("a", "경보", 5f, 0f);
        queue.Enqueue("a", "경보", 1f, 0f);

        queue.Tick(3f);
        Assert.AreEqual(1, Visible(queue).Count, "짧은 알림이 뒤에 왔다고 먼저 지우면 안 됩니다.");
    }

    [Test]
    public void Clear는_전부_비운다()
    {
        ToastQueue queue = new ToastQueue();

        queue.Enqueue("a", "경보", 3f, 0f);
        queue.Clear();

        Assert.AreEqual(0, queue.Count);
    }
}
