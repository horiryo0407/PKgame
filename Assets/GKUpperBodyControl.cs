
using UnityEngine;

public partial class GKDirectJointControl : MonoBehaviour
{
    // --------------------------------
    // 腕専用IK
    // --------------------------------

    private void SolveArmIK(IKArm arm)
    {
        Vector3 shoulderPosition = arm.startShoulderPosition;

        Vector3 targetDirection =
            arm.targetPosition - shoulderPosition;

        float distance = targetDirection.magnitude;

        if (distance < 0.001f)
            return;

        float minDistance =
            Mathf.Abs(arm.upperLength - arm.lowerLength)
            + ikArmLengthMargin;

        float maxDistance =
            arm.upperLength + arm.lowerLength
            - ikArmLengthMargin;

        distance = Mathf.Clamp(distance, minDistance, maxDistance);

        Vector3 direction = targetDirection.normalized;

        Vector3 currentBend =
            arm.startElbowPosition - arm.startShoulderPosition;

        Vector3 bendDirection =
            Vector3.ProjectOnPlane(currentBend, direction);

        if (bendDirection.sqrMagnitude < 0.0001f)
        {
            bendDirection = Vector3.Cross(
                direction,
                targetCamera.transform.forward
            );
        }

        if (bendDirection.sqrMagnitude < 0.0001f)
            bendDirection = Vector3.Cross(direction, Vector3.up);

        bendDirection.Normalize();

        float a = arm.upperLength;
        float b = arm.lowerLength;
        float d = distance;

        float x = (a * a + d * d - b * b) / (2f * d);

        float h = Mathf.Sqrt(
            Mathf.Max(0f, a * a - x * x)
        );

        Vector3 desiredElbow =
            shoulderPosition +
            direction * x +
            bendDirection * h;

        Vector3 desiredUpper =
            desiredElbow - shoulderPosition;

        float upperAngle = Vector3.SignedAngle(
            arm.startUpperDirection,
            desiredUpper,
            arm.startShoulderAxis
        );

        Vector3 oneDegreePositive =
            Quaternion.AngleAxis(1f, arm.startShoulderAxis) *
            arm.startUpperDirection.normalized;

        float verticalChange =
            oneDegreePositive.y -
            arm.startUpperDirection.normalized.y;

        float downSign = verticalChange < 0f ? 1f : -1f;

        float downRelativeAngle = upperAngle * downSign;

        downRelativeAngle = Mathf.Clamp(
            downRelativeAngle,
            -armShoulderLimit,
            armShoulderDownLimit
        );

        upperAngle = downRelativeAngle * downSign;

        arm.targetShoulderRotation =
            Quaternion.AngleAxis(
                upperAngle,
                arm.startShoulderAxis
            ) * arm.startShoulderRotation;

        Quaternion shoulderDelta =
            arm.targetShoulderRotation *
            Quaternion.Inverse(arm.startShoulderRotation);

        Vector3 clampedUpperDirection =
            shoulderDelta * arm.startUpperDirection.normalized;

        desiredElbow =
            shoulderPosition +
            clampedUpperDirection * arm.upperLength;

        Vector3 currentElbowAxis =
            shoulderDelta * arm.startElbowAxis;

        Vector3 currentLowerDirection =
            shoulderDelta * arm.startLowerDirection;

        Quaternion elbowBaseRotation =
            shoulderDelta * arm.startElbowRotation;

        Vector3 desiredLower =
            arm.targetPosition - desiredElbow;

        if (desiredLower.sqrMagnitude > 0.0001f)
        {
            float lowerAngle = Vector3.SignedAngle(
                currentLowerDirection,
                desiredLower,
                currentElbowAxis
            );

            lowerAngle = Mathf.Clamp(
                lowerAngle,
                -armElbowLimit,
                armElbowLimit
            );

            Quaternion elbowDelta = Quaternion.AngleAxis(
                lowerAngle,
                currentElbowAxis
            );

            arm.targetElbowRotation =
                elbowDelta * elbowBaseRotation;

            Vector3 clampedLowerDirection =
                elbowDelta * currentLowerDirection.normalized;

            arm.targetPosition =
                desiredElbow +
                clampedLowerDirection * arm.lowerLength;
        }
    }
}
