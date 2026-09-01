import math, sys, os
sys.path.append(os.path.dirname(os.path.abspath(__file__)))

# chibi_rig는 bpy를 import하므로 함수만 복사해 검산합니다.
def solve(back, down, L1, L2):
    reach = math.hypot(back, down)
    reach = min(max(reach, abs(L1-L2)*1.001+1e-5), (L1+L2)*0.999)
    cos_knee = (L1*L1 + L2*L2 - reach*reach) / (2.0*L1*L2)
    knee_interior = math.acos(min(1.0, max(-1.0, cos_knee)))
    to_foot = math.atan2(back, down)
    cos_off = (reach*reach + L1*L1 - L2*L2) / (2.0*reach*L1)
    offset = math.acos(min(1.0, max(-1.0, cos_off)))
    return math.degrees(to_foot - offset), math.degrees(math.pi - knee_interior)

def forward(thigh_deg, knee_deg, L1, L2):
    """계산한 각도로 실제 발이 어디 가는지 되짚습니다(양수=뒤, 아래로 +down)."""
    t = math.radians(thigh_deg)
    k = math.radians(knee_deg)
    # 허벅지: 아래(+down) 기준 t만큼 뒤로 기움
    knee_back, knee_down = math.sin(t)*L1, math.cos(t)*L1
    # 종아리: 허벅지 방향에서 k만큼 더 기움
    a = t + k
    return knee_back + math.sin(a)*L2, knee_down + math.cos(a)*L2

L1, L2 = 0.19, 0.20
stand = (L1 + L2) * 0.985
print(f"허벅지 {L1}  종아리 {L2}  기본 높이 {stand:.3f}")
print(f"{'목표(뒤,아래)':>18} {'허벅지°':>8} {'무릎°':>8}   {'실제(뒤,아래)':>18}  오차")
for back in (-0.17, -0.08, 0.0, 0.08, 0.17):
    th, kn = solve(back, stand, L1, L2)
    fb, fd = forward(th, kn, L1, L2)
    err = math.hypot(fb-back, fd-stand)
    print(f"  ({back:+.3f}, {stand:.3f})  {th:8.2f} {kn:8.2f}   ({fb:+.3f}, {fd:.3f})  {err:.4f}")
