
using UnityEngine;

public partial class GKDirectJointControl : MonoBehaviour
{
    // 足専用IK
    private void SolveLegIK(IKArm leg)
    {
        if (leg == null || !leg.ready || targetCamera == null) return;

        Vector3 hipPosition = leg.startShoulderPosition;
        Vector3 depthAxis = targetCamera.transform.forward.normalized;

        Vector3 footTarget = leg.draggingKneePoint
            ? leg.legDragStartPosition
            : leg.targetPosition;

        footTarget = hipPosition + Vector3.ProjectOnPlane(
            footTarget - hipPosition, depthAxis);

        float upperLength = leg.upperLength;
        float lowerLength = leg.lowerLength;

        if (upperLength <= 0.001f || lowerLength <= 0.001f) return;

        Vector3 footDirection = footTarget - hipPosition;
        float footDistance = footDirection.magnitude;

        if (footDistance < 0.001f) return;

        footDirection.Normalize();

        float minDistance = Mathf.Abs(upperLength - lowerLength) + 0.001f;
        float maxDistance = upperLength + lowerLength - 0.001f;

        float clampedDistance = Mathf.Clamp(
            footDistance, minDistance, maxDistance);

        footTarget = hipPosition + footDirection * clampedDistance;

        // 開始時の膝の曲がる方向を基準にする
        Vector3 currentBend =
            leg.startElbowPosition - leg.startShoulderPosition;

        Vector3 kneeDirection = Vector3.ProjectOnPlane(
            currentBend, footDirection);

        if (leg.draggingKneePoint)
        {
            kneeDirection = Vector3.ProjectOnPlane(
                leg.kneePolePosition - hipPosition, footDirection);
        }

        if (kneeDirection.sqrMagnitude < 0.0001f)
        {
            kneeDirection = Vector3.ProjectOnPlane(
                leg.startBendDirection, footDirection);
        }

        if (kneeDirection.sqrMagnitude < 0.0001f) return;

        kneeDirection.Normalize();

        // 2本の骨の長さから膝の位置を計算
        float a = upperLength;
        float b = lowerLength;
        float d = clampedDistance;

        float x = (a * a + d * d - b * b) / (2f * d);
        float h = Mathf.Sqrt(Mathf.Max(0f, a * a - x * x));

        Vector3 desiredKneePosition =
            hipPosition + footDirection * x + kneeDirection * h;

        if (leg.draggingKneePoint)
        {
            desiredKneePosition = leg.kneePolePosition;
            desiredKneePosition = hipPosition + Vector3.ProjectOnPlane(
                desiredKneePosition - hipPosition, depthAxis);
        }

        Vector3 desiredUpperDirection =
            desiredKneePosition - hipPosition;

        if (desiredUpperDirection.sqrMagnitude < 0.0001f) return;

        // 太ももの回転
        Vector3 upperDirection = desiredUpperDirection.normalized;

        float thighAngle = Vector3.SignedAngle(
            leg.startUpperDirection.normalized,
            upperDirection,
            leg.startShoulderAxis);

        thighAngle = Mathf.Clamp(
            thighAngle,
            -legThighRotationLimit,
            legThighRotationLimit);

        Quaternion thighDelta = Quaternion.AngleAxis(
            thighAngle, leg.startShoulderAxis);

        leg.targetShoulderRotation =
            thighDelta * leg.startShoulderRotation;

        // 太ももの回転制限を反映した膝の位置
        Vector3 actualKneePosition =
            hipPosition +
            thighDelta * leg.startUpperDirection.normalized * upperLength;

        Vector3 desiredLowerDirection =
            footTarget - actualKneePosition;

        if (desiredLowerDirection.sqrMagnitude < 0.0001f) return;

        // 膝の回転
        Vector3 currentLowerDirection =
            thighDelta * leg.startLowerDirection.normalized;

        Vector3 kneeAxis =
            thighDelta * leg.startElbowAxis;

        if (kneeAxis.sqrMagnitude < 0.0001f) return;

        kneeAxis.Normalize();

        float kneeAngle = Vector3.SignedAngle(
            currentLowerDirection,
            desiredLowerDirection.normalized,
            kneeAxis);

        float kneeLimit = Mathf.Min(
            bendSideLimit, legKneeRotationLimit);

        kneeAngle = Mathf.Clamp(
            kneeAngle, -kneeLimit, kneeLimit);

        Quaternion kneeDelta =
            Quaternion.AngleAxis(kneeAngle, kneeAxis);

        leg.targetElbowRotation =
            kneeDelta * thighDelta * leg.startElbowRotation;
    }
}
