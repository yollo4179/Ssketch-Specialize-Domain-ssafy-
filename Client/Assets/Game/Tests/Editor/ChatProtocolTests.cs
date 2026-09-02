using NUnit.Framework;
using System;

public sealed class ChatProtocolTests
{
    [Test]
    public void RequestCodec_MatchesServerWireLayout()
    {
        byte[] bytes = new ChatRequestCodec().Encode(new ChatRequest("안녕"));
        Assert.That(bytes[0], Is.EqualTo((byte)ChatChannel.Room));
        Assert.That(bytes[1], Is.EqualTo(6));
        Assert.That(bytes[2], Is.EqualTo(0));
        Assert.That(bytes.Length, Is.EqualTo(9));
    }

    [Test]
    public void NotificationCodec_DecodesSenderChannelAndUtf8()
    {
        byte[] bytes = new ChatNotificationCodec().Encode(
            new ChatNotification(42, ChatChannel.Room, "hello"));
        ChatNotification decoded = new ChatNotificationCodec().Decode(bytes);
        Assert.That(decoded.SenderPlayerId, Is.EqualTo(42));
        Assert.That(decoded.Channel, Is.EqualTo(ChatChannel.Room));
        Assert.That(decoded.Content, Is.EqualTo("hello"));
    }

    [Test]
    public void RequestCodec_RejectsPayloadOver512Utf8Bytes()
    {
        Assert.Throws<ArgumentException>(() => new ChatRequestCodec().Encode(
            new ChatRequest(new string('가', 171))));
    }
}
