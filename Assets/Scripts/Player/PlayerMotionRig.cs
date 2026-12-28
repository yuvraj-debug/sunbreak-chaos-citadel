using UnityEngine;

namespace RicochetReaper
{
    /// <summary>
    /// Drives Hero_Vesper's Blender-authored sub-mesh parts procedurally:
    /// gait bob, opposite arm/leg stride, acceleration lean, banking, cloak flutter,
    /// floating solar halo rotation, scarf sway, landing/dash squash, throw snap, and idle breathe!
    /// </summary>
    public class PlayerMotionRig : MonoBehaviour
    {
        public Transform visualRoot;
        public Transform torso;
        public Transform head;
        public Transform cloak;
        public Transform haloCore;
        public Transform armLeft;
        public Transform armRight;
        public Transform legLeft;
        public Transform legRight;
        public Transform scarfL;
        public Transform scarfR;

        public float bobAmp = 0.085f;
        public float stepFreq = 2.8f;
        public float leanDeg = 14f;

        Vector3 _baseVisualScale = Vector3.one;
        Vector3 _torsoBasePos;
        Quaternion _headBaseRot, _cloakBaseRot, _armLBaseRot, _armRBaseRot, _legLBaseRot, _legRBaseRot, _scarfLBase, _scarfRBase;
        float _gaitPhase;
        float _speedBlend;
        float _throwAnim;
        float _catchPop;
        float _squashTimer;
        Vector3 _currentTilt;

        void Start()
        {
            AutoBindParts();
            if (visualRoot != null) _baseVisualScale = visualRoot.localScale;
            if (torso != null) _torsoBasePos = torso.localPosition;
            if (head != null) _headBaseRot = head.localRotation;
            if (cloak != null) _cloakBaseRot = cloak.localRotation;
            if (armLeft != null) _armLBaseRot = armLeft.localRotation;
            if (armRight != null) _armRBaseRot = armRight.localRotation;
            if (legLeft != null) _legLBaseRot = legLeft.localRotation;
            if (legRight != null) _legRBaseRot = legRight.localRotation;
            if (scarfL != null) _scarfLBase = scarfL.localRotation;
            if (scarfR != null) _scarfRBase = scarfR.localRotation;
        }

        public void AutoBindParts()
        {
            if (visualRoot == null)
            {
                var child = transform.Find("HeroVisual");
                visualRoot = child != null ? child : transform;
            }
            foreach (var t in visualRoot.GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "Body_Torso": if (torso == null) torso = t; break;
                    case "Head_Helm": if (head == null) head = t; break;
                    case "Cloak_Back": if (cloak == null) cloak = t; break;
                    case "Halo_Core": if (haloCore == null) haloCore = t; break;
                    case "Arm_Left": if (armLeft == null) armLeft = t; break;
                    case "Arm_Right": if (armRight == null) armRight = t; break;
                    case "Leg_Left": if (legLeft == null) legLeft = t; break;
                    case "Leg_Right": if (legRight == null) legRight = t; break;
                    case "Scarf_Tail_L": if (scarfL == null) scarfL = t; break;
                    case "Scarf_Tail_R": if (scarfR == null) scarfR = t; break;
                }
            }
        }

        public void TriggerThrow() => _throwAnim = 1f;
        public void TriggerCatchPop() { _catchPop = 1f; _squashTimer = 0.16f; }
        public void TriggerDashStretch() => _squashTimer = 0.18f;

        public void Animate(Vector3 localVelocity, float speedNorm, float aimYawDelta, bool isDashing, float dt)
        {
            _speedBlend = Mathf.MoveTowards(_speedBlend, Mathf.Clamp01(speedNorm), dt * 7f);
            float t = Time.unscaledTime;
            if (_speedBlend > 0.05f)
                _gaitPhase += dt * stepFreq * Mathf.PI * 2f * (0.65f + _speedBlend * 0.55f);

            float gaitSin = Mathf.Sin(_gaitPhase);
            float gaitAbs = Mathf.Abs(gaitSin);

            // Idle breathe + gait bob
            float idleBob = Mathf.Sin(t * 2.2f) * 0.025f;
            float runBob = gaitAbs * bobAmp * _speedBlend;
            if (torso != null)
                torso.localPosition = _torsoBasePos + Vector3.up * Mathf.Lerp(idleBob, runBob, _speedBlend);

            // Velocity lean & bank on visualRoot
            Vector3 targetTilt = new Vector3(
                Mathf.Clamp(localVelocity.z * leanDeg, -18f, isDashing ? 28f : 18f),
                0f,
                Mathf.Clamp(-localVelocity.x * (leanDeg * 0.85f), -16f, 16f)
            );
            _currentTilt = Vector3.Lerp(_currentTilt, targetTilt, dt * 12f);
            if (visualRoot != null)
            {
                visualRoot.localRotation = Quaternion.Euler(_currentTilt.x, 0f, _currentTilt.z + gaitSin * 2.2f * _speedBlend);
                float sq = 0f;
                if (_squashTimer > 0f)
                {
                    _squashTimer = Mathf.Max(0f, _squashTimer - dt);
                    sq = Mathf.Sin((_squashTimer / 0.18f) * Mathf.PI);
                }
                float pop = _catchPop > 0f ? Mathf.Sin(_catchPop * Mathf.PI) * 0.16f : 0f;
                _catchPop = Mathf.Max(0f, _catchPop - dt * 6f);
                Vector3 s = isDashing
                    ? new Vector3(0.86f, 0.92f, 1.24f)
                    : new Vector3(1f + pop - sq * 0.06f, 1f + pop + sq * 0.10f, 1f + pop - sq * 0.06f);
                visualRoot.localScale = Vector3.Scale(_baseVisualScale, s);
            }

            // Head subtle counter-turn toward aim
            if (head != null)
                head.localRotation = _headBaseRot * Quaternion.Euler(Mathf.Sin(t * 1.8f) * 2f, Mathf.Clamp(aimYawDelta * 0.35f, -32f, 32f), 0f);

            // Stride legs & swinging arms
            float swing = gaitSin * 34f * _speedBlend;
            if (legLeft != null) legLeft.localRotation = _legLBaseRot * Quaternion.Euler(swing, 0f, 0f);
            if (legRight != null) legRight.localRotation = _legRBaseRot * Quaternion.Euler(-swing, 0f, 0f);

            _throwAnim = Mathf.Max(0f, _throwAnim - dt * 5.2f);
            float throwPitch = Mathf.Sin(_throwAnim * Mathf.PI) * -68f;
            if (armLeft != null) armLeft.localRotation = _armLBaseRot * Quaternion.Euler(-swing * 0.72f + 10f * _speedBlend, 0f, -8f);
            if (armRight != null) armRight.localRotation = _armRBaseRot * Quaternion.Euler(swing * 0.55f + throwPitch, Mathf.Sin(_throwAnim * Mathf.PI) * 35f, 8f);

            // Cloak & twin scarves billow behind movement
            float billow = 12f + _speedBlend * 32f + (isDashing ? 22f : 0f) + Mathf.Sin(t * 4.5f) * 5f;
            if (cloak != null) cloak.localRotation = _cloakBaseRot * Quaternion.Euler(billow, 0f, gaitSin * 4f * _speedBlend);
            if (scarfL != null) scarfL.localRotation = _scarfLBase * Quaternion.Euler(billow * 1.15f + Mathf.Sin(t * 6.5f) * 7f, -10f, -6f);
            if (scarfR != null) scarfR.localRotation = _scarfRBase * Quaternion.Euler(billow * 1.15f + Mathf.Cos(t * 6.2f) * 7f, 10f, 6f);

            // Floating solar halo core spins smoothly on back
            if (haloCore != null)
                haloCore.Rotate(Vector3.forward, dt * (55f + _speedBlend * 110f + (isDashing ? 260f : 0f)), Space.Self);
        }
    }
}
