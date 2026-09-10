public enum eCameraViewMode
{
    FirstPerson,
    ThirdPerson,

    /// <summary>우클릭 홀드로 들어가는 견착 조준 시점입니다. 완전한 1인칭이 아니라
    /// 어깨 너머로 바짝 붙는 3인칭이며, 조준선이 보이고 원거리 무기를 쏠 수 있습니다.
    ///
    /// 1인칭과 따로 두는 이유: 무기 소켓은 3인칭처럼 <b>몸</b>에 붙어야 하지만
    /// (1인칭은 카메라에 붙습니다), 캐릭터 회전은 1인칭처럼 <b>카메라를 따라가야</b>
    /// 합니다. 두 성질이 갈리므로 기존 두 모드 중 하나로 대신할 수 없습니다.
    /// "지금 조준 중인가"는 <see cref="PlayerCameraController.IsAiming"/>으로 묻습니다.</summary>
    Aim
}
