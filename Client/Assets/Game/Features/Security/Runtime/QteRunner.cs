using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 키보드를 읽어 <see cref="QteSession"/>을 굴리는 컴포넌트입니다.
///
/// <c>q w e r a s d f</c>는 InputActionAsset에 배선하지 않고 장치를 직접 읽습니다.
/// <c>CanvasPainter</c>(브러시 전환 B, 지우개 X, 팔레트 1~8)와 같은 방식입니다 —
/// QTE 키는 리바인딩 대상이 아니라 <b>화면에 그대로 표시되는 문자</b>여서, 바인딩을
/// 거치면 표시 문자와 실제 키가 어긋날 수 있습니다.
///
/// E·R·F가 각각 상호작용·던지기·그리기와 겹치지만, QTE가 도는 동안에는 대상
/// (<see cref="DoorLock"/>)이 <c>HoldsInteractorInPlace</c>를 켜서 이동과 상호작용을
/// 잠그므로 충돌하지 않습니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class QteRunner : MonoBehaviour
{
    private static readonly Key[] DeviceKeys =
    {
        Key.Q, Key.W, Key.E, Key.R,
        Key.A, Key.S, Key.D, Key.F
    };

    private readonly QteSession _session = new QteSession();

    /// <summary>QTE를 시작한 프레임입니다. 그 프레임의 입력은 받지 않습니다 —
    /// 시작 키(E)가 시퀀스 키이기도 해서, 같은 프레임에 읽으면 QTE를 여는 입력이
    /// 첫 글자로 소비되어 시작하자마자 틀린 것이 됩니다.</summary>
    private int _beganFrame = -1;

    /// <summary>성공했을 때 한 번 호출됩니다.</summary>
    public event Action Succeeded;

    /// <summary>틀리거나 시간 초과로 처음부터 되돌아갔을 때 호출됩니다.</summary>
    public event Action Restarted;

    public QteSession Session => _session;

    public bool IsRunning => _session.IsRunning;

    public void Begin(QteChallenge challenge)
    {
        if (challenge == null)
        {
            throw new ArgumentNullException(nameof(challenge));
        }

        _session.Begin(challenge, Time.time);
        _beganFrame = Time.frameCount;
    }

    public void Cancel()
    {
        _session.Cancel();
        _session.Reset();
        _beganFrame = -1;
    }

    private void Update()
    {
        if (!_session.IsRunning)
        {
            return;
        }

        if (Time.frameCount == _beganFrame)
        {
            return;
        }

        float now = Time.time;

        if (_session.Tick(now))
        {
            Restarted?.Invoke();
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        for (int i = 0; i < DeviceKeys.Length; i++)
        {
            if (!keyboard[DeviceKeys[i]].wasPressedThisFrame)
            {
                continue;
            }

            eQtePressResult result = _session.Press(QteKeys.Pool[i], now);

            if (result == eQtePressResult.Wrong)
            {
                Restarted?.Invoke();
            }
            else if (result == eQtePressResult.Completed)
            {
                Succeeded?.Invoke();
            }

            // 한 프레임에 두 키가 동시에 눌렸을 때 두 번째 키로 "틀렸다"고 판정하면
            // 사람이 인지하지 못하는 실패가 납니다. 프레임당 하나만 받습니다.
            return;
        }
    }

    private void OnDisable()
    {
        if (_session.IsRunning)
        {
            Cancel();
        }
    }
}
