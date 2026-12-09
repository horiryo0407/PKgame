
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class GKDirectJointControl : MonoBehaviour
{
    [Header("基本設定")]
    public bool enableEditing = true;
    public Camera targetCamera;

    [Header("黄色い操作ポイント")]
    public float pointClickDistance = 25f;
    public float pointDepthOffset = 0.05f;
    public float pointSizePixels = 18f;

    [Header("操作感")]
    [Range(0.1f, 2f)]
    public float rotationSensitivity = 0.7f;

    [Range(1f, 30f)]
    public float smoothSpeed = 15f;

    [Header("回転制限")]
    public float shoulderBlueLimit = 35f;
    public float bendSideLimit = 20f;
    public float thighSideLimit = 45f;

    [Header("手首・足先IK設定")]
    public float ikPointClickDistance = 35f;
    public float ikDragSensitivity = 1f;
    public float ikArmLengthMargin = 0.02f;

    private class JointPoint
    {
        public Transform bone;
        public GameObject point;
        public LineRenderer line;

        public float currentAngle;
        public float targetAngle;
        public float minAngle;
        public float maxAngle;

        public Quaternion startRotation;
        public Quaternion targetRotation;
    }

    private class IKArm
    {
        public string label;

        public Transform shoulder;
        public Transform elbow;
        public Transform hand;

        public GameObject point;
        public LineRenderer line;

        public float upperLength;
        public float lowerLength;

        public Vector3 targetPosition;
        public Vector3 dragOffset;

        public Plane dragPlane;

        public bool ready;
    }

    private readonly List<JointPoint> joints =
        new List<JointPoint>();

    private JointPoint selectedJoint;

    private IKArm leftArm;
    private IKArm rightArm;

    private IKArm leftLeg;
    private IKArm rightLeg;

    private IKArm selectedArm;

    private Vector3 selectedWorldAxis;
    private Plane rotationPlane;
    private Vector3 previousWorldVector;
    private Vector2 previousScreenVector;

    private bool useWorldPlane;
    private bool dragging;

    private Material pointMaterial;
    private Material lineMaterial;

    private static readonly string[] TargetJointNames =
    {
        "rShldrBend",
        "lShldrBend",
        "rForearmBend",
        "lForearmBend",
        "lThighBend",
        "rThighBend",
        "lShin",
        "rShin"
    };

    private void Start()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        CreateMaterials();
        CreateJointPoints();

        // 左腕
        leftArm = CreateIKArm(
            "左腕",
            "lShldrBend",
            "lForearmBend",
            "lHand"
        );

        // 右腕
        rightArm = CreateIKArm(
            "右腕",
            "rShldrBend",
            "rForearmBend",
            "rHand"
        );

        // 左足
        leftLeg = CreateIKArm(
            "左足",
            "lThighBend",
            "lShin",
            "lFoot"
        );

        // 右足
        rightLeg = CreateIKArm(
            "右足",
            "rThighBend",
            "rShin",
            "rFoot"
        );

        SetEditing(enableEditing);
    }

    private void Update()
    {
        if (!enableEditing || targetCamera == null)
            return;

        UpdatePointPositions();
        UpdateIKPointPositions();
        UpdateJointRotations();

        if (Mouse.current == null)
            return;

        Vector2 mousePosition =
            Mouse.current.position.ReadValue();

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            // IKポイントを優先して選択
            if (!TrySelectIKArm(mousePosition))
                TrySelectJoint(mousePosition);
        }

        if (Mouse.current.leftButton.isPressed)
        {
            if (selectedArm != null && dragging)
                MoveIKTarget(mousePosition);

            else if (selectedJoint != null && dragging)
                CalculateRotation(mousePosition);
        }

        if (Mouse.current.leftButton.wasReleasedThisFrame)
            EndDrag();
    }

    private void LateUpdate()
    {
        if (!enableEditing)
            return;

        if (selectedArm != null && dragging)
        {
            SolveIK(selectedArm);

            // IKで動かした関節の回転を保存
            SaveIKRotations(selectedArm);
        }

        UpdateIKPointPositions();
    }

    private void CreateMaterials()
    {
        Shader shader =
            Shader.Find("Universal Render Pipeline/Unlit");

        if (shader == null)
            shader = Shader.Find("Unlit/Color");

        if (shader == null)
            shader = Shader.Find("Sprites/Default");

        pointMaterial = new Material(shader);
        pointMaterial.color = Color.yellow;
        pointMaterial.renderQueue = 4000;

        lineMaterial = new Material(shader);
        lineMaterial.color = Color.yellow;
        lineMaterial.renderQueue = 4000;
    }

    // --------------------------------
    // 通常の関節ポイント
    // --------------------------------

    private void CreateJointPoints()
    {
        GKBoneHandle[] handles =
            GetComponentsInChildren<GKBoneHandle>(true);

        HashSet<Transform> createdBones =
            new HashSet<Transform>();

        foreach (string targetName in TargetJointNames)
        {
            foreach (GKBoneHandle handle in handles)
            {
                if (handle == null)
                    continue;

                if (handle.handleType !=
                    GKBoneHandle.HandleType.Rotate)
                    continue;

                if (handle.transform.name != targetName)
                    continue;

                if (!createdBones.Add(handle.transform))
                    continue;

                CreateOnePoint(handle.transform);
            }
        }

        Debug.Log(
            "黄色い関節ポイント生成数：" + joints.Count
        );

        if (joints.Count != 8)
        {
            Debug.LogWarning(
                "操作ポイントが8個ではありません。" +
                "関節名とGKBoneHandleを確認してください。"
            );
        }
    }

    private void CreateOnePoint(Transform bone)
    {
        JointPoint joint = new JointPoint();

        joint.bone = bone;
        joint.currentAngle = 0f;
        joint.targetAngle = 0f;

        float limit = GetJointLimit(bone.name);

        joint.minAngle = -limit;
        joint.maxAngle = limit;

        joint.startRotation = bone.rotation;
        joint.targetRotation = bone.rotation;

        GameObject point = GameObject.CreatePrimitive(
            PrimitiveType.Sphere
        );

        point.name = "YellowPoint_" + bone.name;

        Collider col = point.GetComponent<Collider>();

        if (col != null)
            Destroy(col);

        point.GetComponent<Renderer>().material =
            pointMaterial;

        joint.point = point;

        GameObject lineObject = new GameObject(
            "YellowPointLine_" + bone.name
        );

        joint.line = lineObject.AddComponent<LineRenderer>();

        joint.line.positionCount = 2;
        joint.line.startWidth = 0.008f;
        joint.line.endWidth = 0.008f;
        joint.line.material = lineMaterial;
        joint.line.useWorldSpace = true;

        joints.Add(joint);
    }

    private float GetJointLimit(string boneName)
    {
        string name = boneName.ToLower();

        if (name.Contains("shldr"))
            return shoulderBlueLimit;

        if (name.Contains("forearm"))
            return bendSideLimit;

        if (name.Contains("shin"))
            return bendSideLimit;

        if (name.Contains("thigh"))
            return thighSideLimit;

        return 85f;
    }

    private void UpdatePointPositions()
    {
        foreach (JointPoint joint in joints)
        {
            if (joint.bone == null || joint.point == null)
                continue;

            Vector3 boneScreen =
                targetCamera.WorldToScreenPoint(
                    joint.bone.position
                );

            if (boneScreen.z <= 0f)
            {
                joint.point.SetActive(false);
                joint.line.enabled = false;
                continue;
            }

            joint.point.SetActive(true);
            joint.line.enabled = true;

            Vector3 pointScreen = boneScreen;
            pointScreen.z -= pointDepthOffset;

            Vector3 pointWorld =
                targetCamera.ScreenToWorldPoint(pointScreen);

            joint.point.transform.position = pointWorld;

            float worldSize =
                GetPointWorldSize(pointScreen.z);

            joint.point.transform.localScale =
                Vector3.one * worldSize;

            joint.line.SetPosition(
                0,
                joint.bone.position
            );

            joint.line.SetPosition(
                1,
                pointWorld
            );
        }
    }

    private float GetPointWorldSize(float depth)
    {
        if (targetCamera.orthographic)
        {
            return targetCamera.orthographicSize * 2f
                / Screen.height * pointSizePixels;
        }

        return depth * 2f *
            Mathf.Tan(
                targetCamera.fieldOfView *
                0.5f * Mathf.Deg2Rad
            ) / Screen.height * pointSizePixels;
    }

    // --------------------------------
    // IKポイントの作成
    // --------------------------------

    private Transform FindBone(string boneName)
    {
        Transform[] allBones =
            GetComponentsInChildren<Transform>(true);

        foreach (Transform bone in allBones)
        {
            if (bone.name == boneName)
                return bone;
        }

        return null;
    }

    private IKArm CreateIKArm(
        string label,
        string shoulderName,
        string elbowName,
        string handName)
    {
        IKArm arm = new IKArm();

        arm.label = label;
        arm.shoulder = FindBone(shoulderName);
        arm.elbow = FindBone(elbowName);
        arm.hand = FindBone(handName);

        if (arm.shoulder == null ||
            arm.elbow == null ||
            arm.hand == null)
        {
            Debug.LogWarning(
                label + "のIKを作成できません。" +
                "ボーン名を確認してください。"
            );

            return arm;
        }

        arm.upperLength = Vector3.Distance(
            arm.shoulder.position,
            arm.elbow.position
        );

        arm.lowerLength = Vector3.Distance(
            arm.elbow.position,
            arm.hand.position
        );

        arm.targetPosition = arm.hand.position;

        GameObject point = GameObject.CreatePrimitive(
            PrimitiveType.Sphere
        );

        point.name = "IKPoint_" + label;

        Collider col = point.GetComponent<Collider>();

        if (col != null)
            Destroy(col);

        point.GetComponent<Renderer>().material =
            pointMaterial;

        arm.point = point;

        GameObject lineObject = new GameObject(
            "IKLine_" + label
        );

        arm.line = lineObject.AddComponent<LineRenderer>();

        arm.line.positionCount = 2;
        arm.line.startWidth = 0.008f;
        arm.line.endWidth = 0.008f;
        arm.line.material = lineMaterial;
        arm.line.useWorldSpace = true;

        arm.ready = true;

        Debug.Log(label + "のIKポイントを作成しました。");

        return arm;
    }

    private void UpdateIKPointPositions()
    {
        UpdateOneIKPoint(leftArm);
        UpdateOneIKPoint(rightArm);
        UpdateOneIKPoint(leftLeg);
        UpdateOneIKPoint(rightLeg);
    }

    private void UpdateOneIKPoint(IKArm arm)
    {
        if (arm == null || !arm.ready)
            return;

        Vector3 handPosition = arm.hand.position;

        Vector3 displayPosition =
            selectedArm == arm && dragging
            ? arm.targetPosition
            : handPosition;

        Vector3 screen =
            targetCamera.WorldToScreenPoint(displayPosition);

        if (screen.z <= 0f)
        {
            arm.point.SetActive(false);
            arm.line.enabled = false;
            return;
        }

        arm.point.SetActive(true);
        arm.line.enabled = true;

        screen.z -= pointDepthOffset;

        Vector3 pointWorld =
            targetCamera.ScreenToWorldPoint(screen);

        arm.point.transform.position = pointWorld;

        float size = GetPointWorldSize(screen.z);

        arm.point.transform.localScale =
            Vector3.one * size;

        arm.line.SetPosition(0, handPosition);
        arm.line.SetPosition(1, pointWorld);
    }

    // --------------------------------
    // IKポイントの選択とドラッグ
    // --------------------------------

    private bool TrySelectIKArm(Vector2 mousePosition)
    {
        selectedArm = null;

        float closest = ikPointClickDistance;

        CheckIKArm(leftArm, mousePosition, ref closest);
        CheckIKArm(rightArm, mousePosition, ref closest);
        CheckIKArm(leftLeg, mousePosition, ref closest);
        CheckIKArm(rightLeg, mousePosition, ref closest);

        if (selectedArm == null)
            return false;

        selectedJoint = null;
        dragging = true;

        selectedArm.targetPosition =
            selectedArm.hand.position;

        selectedArm.dragPlane = new Plane(
            targetCamera.transform.forward,
            selectedArm.hand.position
        );

        Ray ray = targetCamera.ScreenPointToRay(
            mousePosition
        );

        if (selectedArm.dragPlane.Raycast(
            ray, out float enter))
        {
            Vector3 hitPosition = ray.GetPoint(enter);

            selectedArm.dragOffset =
                selectedArm.hand.position - hitPosition;
        }
        else
        {
            selectedArm.dragOffset = Vector3.zero;
        }

        return true;
    }

    private void CheckIKArm(
        IKArm arm,
        Vector2 mousePosition,
        ref float closest)
    {
        if (arm == null || !arm.ready ||
            arm.point == null || !arm.point.activeSelf)
            return;

        Vector3 displayPosition =
            arm.hand.position;

        Vector2 screen =
            targetCamera.WorldToScreenPoint(displayPosition);

        float distance = Vector2.Distance(
            mousePosition,
            screen
        );

        if (distance < closest)
        {
            closest = distance;
            selectedArm = arm;
        }
    }

    private void MoveIKTarget(Vector2 mousePosition)
    {
        if (selectedArm == null)
            return;

        Ray ray = targetCamera.ScreenPointToRay(
            mousePosition
        );

        if (selectedArm.dragPlane.Raycast(
            ray, out float enter))
        {
            Vector3 hitPosition = ray.GetPoint(enter);

            selectedArm.targetPosition =
                Vector3.Lerp(
                    selectedArm.targetPosition,
                    hitPosition + selectedArm.dragOffset,
                    ikDragSensitivity
                );
        }
    }

    // --------------------------------
    // 2ボーンIK
    // --------------------------------

    private void SolveIK(IKArm arm)
    {
        if (arm == null || !arm.ready)
            return;

        Vector3 shoulderPosition =
            arm.shoulder.position;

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

        distance = Mathf.Clamp(
            distance,
            minDistance,
            maxDistance
        );

        Vector3 direction = targetDirection.normalized;

        Vector3 currentBend =
            arm.elbow.position - shoulderPosition;

        Vector3 bendDirection =
            Vector3.ProjectOnPlane(
                currentBend,
                direction
            );

        if (bendDirection.sqrMagnitude < 0.0001f)
        {
            bendDirection = Vector3.Cross(
                direction,
                targetCamera.transform.forward
            );
        }

        if (bendDirection.sqrMagnitude < 0.0001f)
        {
            bendDirection = Vector3.Cross(
                direction,
                Vector3.up
            );
        }

        bendDirection.Normalize();

        float a = arm.upperLength;
        float b = arm.lowerLength;
        float d = distance;

        float x = (
            a * a + d * d - b * b
        ) / (2f * d);

        float h = Mathf.Sqrt(
            Mathf.Max(0f, a * a - x * x)
        );

        Vector3 desiredElbow =
            shoulderPosition +
            direction * x +
            bendDirection * h;

        Vector3 currentUpper =
            arm.elbow.position - arm.shoulder.position;

        Vector3 desiredUpper =
            desiredElbow - arm.shoulder.position;

        arm.shoulder.rotation =
            Quaternion.FromToRotation(
                currentUpper,
                desiredUpper
            ) * arm.shoulder.rotation;

        Vector3 currentLower =
            arm.hand.position - arm.elbow.position;

        Vector3 desiredLower =
            arm.targetPosition - arm.elbow.position;

        if (currentLower.sqrMagnitude > 0.0001f &&
            desiredLower.sqrMagnitude > 0.0001f)
        {
            arm.elbow.rotation =
                Quaternion.FromToRotation(
                    currentLower,
                    desiredLower
                ) * arm.elbow.rotation;
        }
    }

    private void SaveIKRotations(IKArm arm)
    {
        SaveOneIKRotation(arm.shoulder);
        SaveOneIKRotation(arm.elbow);
    }

    private void SaveOneIKRotation(Transform bone)
    {
        foreach (JointPoint joint in joints)
        {
            if (joint.bone != bone)
                continue;

            joint.startRotation = bone.rotation;
            joint.targetRotation = bone.rotation;
            joint.targetAngle = 0f;
            joint.currentAngle = 0f;
        }
    }

    // --------------------------------
    // 通常の関節ドラッグ
    // --------------------------------

    private void TrySelectJoint(Vector2 mousePosition)
    {
        selectedJoint = null;

        float closestDistance = pointClickDistance;

        foreach (JointPoint joint in joints)
        {
            if (joint.point == null ||
                !joint.point.activeSelf)
                continue;

            Vector2 pointScreen =
                targetCamera.WorldToScreenPoint(
                    joint.point.transform.position
                );

            float distance = Vector2.Distance(
                mousePosition,
                pointScreen
            );

            if (distance < closestDistance)
            {
                closestDistance = distance;
                selectedJoint = joint;
            }
        }

        if (selectedJoint == null)
            return;

        selectedArm = null;

        BeginDrag(mousePosition);
    }

    private void BeginDrag(Vector2 mousePosition)
    {
        dragging = true;

        selectedWorldAxis =
            selectedJoint.bone.TransformDirection(
                Vector3.forward
            ).normalized;

        rotationPlane = new Plane(
            selectedWorldAxis,
            selectedJoint.bone.position
        );

        float axisViewDot = Mathf.Abs(
            Vector3.Dot(
                targetCamera.transform.forward,
                selectedWorldAxis
            )
        );

        useWorldPlane = axisViewDot >= 0.15f;

        Ray ray =
            targetCamera.ScreenPointToRay(mousePosition);

        if (useWorldPlane &&
            rotationPlane.Raycast(ray, out float enter))
        {
            previousWorldVector =
                ray.GetPoint(enter) -
                selectedJoint.bone.position;
        }
        else
        {
            useWorldPlane = false;

            Vector2 boneScreen =
                targetCamera.WorldToScreenPoint(
                    selectedJoint.bone.position
                );

            previousScreenVector =
                mousePosition - boneScreen;
        }
    }

    private void CalculateRotation(Vector2 mousePosition)
    {
        if (selectedJoint == null)
            return;

        float angle = 0f;

        if (useWorldPlane)
        {
            Ray ray =
                targetCamera.ScreenPointToRay(mousePosition);

            if (rotationPlane.Raycast(ray, out float enter))
            {
                Vector3 currentWorldVector =
                    ray.GetPoint(enter) -
                    selectedJoint.bone.position;

                if (currentWorldVector.sqrMagnitude > 0.0001f &&
                    previousWorldVector.sqrMagnitude > 0.0001f)
                {
                    angle = Vector3.SignedAngle(
                        previousWorldVector,
                        currentWorldVector,
                        selectedWorldAxis
                    );

                    previousWorldVector =
                        currentWorldVector;
                }
            }
        }
        else
        {
            Vector2 boneScreen =
                targetCamera.WorldToScreenPoint(
                    selectedJoint.bone.position
                );

            Vector2 currentVector =
                mousePosition - boneScreen;

            if (currentVector.sqrMagnitude > 25f &&
                previousScreenVector.sqrMagnitude > 25f)
            {
                angle = Vector2.SignedAngle(
                    previousScreenVector,
                    currentVector
                );

                previousScreenVector = currentVector;
            }
            else if (currentVector.sqrMagnitude > 25f)
            {
                previousScreenVector = currentVector;
            }
        }

        angle *= rotationSensitivity;

        selectedJoint.targetAngle = Mathf.Clamp(
            selectedJoint.targetAngle + angle,
            selectedJoint.minAngle,
            selectedJoint.maxAngle
        );

        selectedJoint.targetRotation =
            Quaternion.AngleAxis(
                selectedJoint.targetAngle,
                selectedWorldAxis
            ) * selectedJoint.startRotation;
    }

    private void UpdateJointRotations()
    {
        foreach (JointPoint joint in joints)
        {
            if (joint.bone == null)
                continue;

            // IKで操作中の関節はIK側に任せる
            if (selectedArm != null &&
                dragging &&
                (joint.bone == selectedArm.shoulder ||
                 joint.bone == selectedArm.elbow))
            {
                continue;
            }

            joint.bone.rotation =
                Quaternion.Slerp(
                    joint.bone.rotation,
                    joint.targetRotation,
                    smoothSpeed * Time.deltaTime
                );
        }
    }

    private void EndDrag()
    {
        dragging = false;

        // IKで動かした姿勢を保持する
        if (selectedArm != null)
            SaveIKRotations(selectedArm);

        selectedJoint = null;
        selectedArm = null;
    }

    // --------------------------------
    // 編集モード切り替え
    // --------------------------------

    public void SetEditing(bool enabled)
    {
        enableEditing = enabled;

        foreach (JointPoint joint in joints)
        {
            if (joint.point != null)
                joint.point.SetActive(enabled);

            if (joint.line != null)
                joint.line.enabled = enabled;
        }

        SetIKPointsActive(leftArm, enabled);
        SetIKPointsActive(rightArm, enabled);
        SetIKPointsActive(leftLeg, enabled);
        SetIKPointsActive(rightLeg, enabled);

        EndDrag();
    }

    private void SetIKPointsActive(IKArm arm, bool enabled)
    {
        if (arm == null)
            return;

        if (arm.point != null)
            arm.point.SetActive(enabled);

        if (arm.line != null)
            arm.line.enabled = enabled;
    }

    private void OnDestroy()
    {
        foreach (JointPoint joint in joints)
        {
            if (joint.point != null)
                Destroy(joint.point);

            if (joint.line != null)
                Destroy(joint.line.gameObject);
        }

        DestroyIKArm(leftArm);
        DestroyIKArm(rightArm);
        DestroyIKArm(leftLeg);
        DestroyIKArm(rightLeg);

        if (pointMaterial != null)
            Destroy(pointMaterial);

        if (lineMaterial != null)
            Destroy(lineMaterial);
    }

    private void DestroyIKArm(IKArm arm)
    {
        if (arm == null)
            return;

        if (arm.point != null)
            Destroy(arm.point);

        if (arm.line != null)
            Destroy(arm.line.gameObject);
    }
}
