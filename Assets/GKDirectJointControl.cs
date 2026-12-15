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
    public float shoulderBlueLimit = 45f;
    public float bendSideLimit = 30f;
    public float thighSideLimit = 45f;

    [Header("腕のIK可動域（人間の目安）")]
    [Tooltip("肩を万歳方向へ動かせる最大角度")]
    public float armShoulderLimit = 90f;

    [Tooltip("初期姿勢から気を付け方向へ下げられる角度")]
    [Range(0f, 45f)]
    public float armShoulderDownLimit = 10f;

    [Tooltip("肘のIK最大屈曲角度")]
    public float armElbowLimit = 140f;

    [Header("足のIK可動域")]
    [Tooltip("太ももの回転制限")]
    [Range(1f, 180f)]
    public float legThighRotationLimit = 75f;

    [Tooltip("膝の横方向の回転制限")]
    [Range(1f, 180f)]
    public float legKneeRotationLimit = 120f;

    [Header("手首・足先IK設定")]
    public float ikPointClickDistance = 35f;
    public float ikDragSensitivity = 1f;

    [Range(1f, 30f)]
    public float ikTargetSmoothSpeed = 12f;

    public float ikArmLengthMargin = 0.02f;

    [Header("GK全体の移動ハンドル")]
    [Tooltip("GK全体を動かすTransform。空欄ならこのスクリプトが付いているオブジェクトを動かす")]
    public Transform movementRoot;

    [Tooltip("移動ハンドルの円の半径（画面上のピクセル）")]
    public float moveHandleRadiusPixels = 38f;

    [Tooltip("円をクリックしたと判定する幅（画面上のピクセル）")]
    public float moveHandleClickDistance = 18f;

    [Tooltip("円の線の太さ")]
    public float moveHandleLineWidth = 0.012f;

    [Tooltip("円の色")]
    public Color moveHandleColor = Color.cyan;

    [Header("移動円の位置調整")]
    public float moveHandleHeightOffset = 0.2f;
    public float moveHandleForwardOffset = 0.2f;

    private const float LegReturnSnapDistance = 0.05f;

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

        public Vector3 startShoulderPosition;
        public Vector3 startElbowPosition;

        public Vector3 startUpperDirection;
        public Vector3 startLowerDirection;

        public Vector3 startShoulderAxis;
        public Vector3 startElbowAxis;

        public Vector3 startBendDirection;

        public Vector3 legDragStartPosition;
        public Vector3 legMoveAxis;

        // 膝ポイント操作用
        public bool draggingKneePoint;
        public Vector3 kneePoleStartPosition;
        public Vector3 kneePolePosition;

        public Quaternion startShoulderRotation;
        public Quaternion startElbowRotation;

        public Quaternion targetShoulderRotation;
        public Quaternion targetElbowRotation;
    }

    private readonly List<JointPoint> joints =
        new List<JointPoint>();

    private JointPoint selectedJoint;

    private IKArm leftArm;
    private IKArm rightArm;
    private IKArm leftLeg;
    private IKArm rightLeg;

    private IKArm selectedArm;

    // 膝ポイントを直接操作しているときのIK
    private IKArm selectedKneeLeg;

    private Vector3 selectedWorldAxis;
    private Plane rotationPlane;
    private Vector3 previousWorldVector;
    private Vector2 previousScreenVector;

    private bool useWorldPlane;
    private bool dragging;

    private Material pointMaterial;
    private Material lineMaterial;
    private Material moveHandleMaterial;

    private Transform hipBone;
    private GameObject moveHandleObject;
    private LineRenderer moveHandleLine;

    private bool movingBody;
    private Plane movePlane;
    private Vector3 previousMoveHit;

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

        if (movementRoot == null)
            movementRoot = transform;

        hipBone = FindBone("hip");
        CreateMoveHandle();

        leftArm = CreateIKArm(
            "左腕", "lShldrBend", "lForearmBend", "lHand"
        );

        rightArm = CreateIKArm(
            "右腕", "rShldrBend", "rForearmBend", "rHand"
        );

        leftLeg = CreateIKArm(
            "左足", "lThighBend", "lShin", "lFoot"
        );

        rightLeg = CreateIKArm(
            "右足", "rThighBend", "rShin", "rFoot"
        );

        SetEditing(enableEditing);
    }

    private void Update()
    {
        if (!enableEditing || targetCamera == null)
            return;

        UpdatePointPositions();
        UpdateIKPointPositions();
        UpdateMoveHandlePosition();
        UpdateJointRotations();

        if (Mouse.current == null)
            return;

        Vector2 mousePosition =
            Mouse.current.position.ReadValue();

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            if (!TrySelectMoveHandle(mousePosition))
            {
                if (!TrySelectIKArm(mousePosition))
                    TrySelectJoint(mousePosition);
            }
        }

        if (Mouse.current.leftButton.isPressed)
        {
            if (movingBody && dragging)
            {
                MoveBody(mousePosition);
            }
            else if (selectedKneeLeg != null && dragging)
            {
                MoveKneePole(mousePosition);
            }
            else if (selectedArm != null && dragging)
            {
                MoveIKTarget(mousePosition);
            }
            else if (selectedJoint != null && dragging)
            {
                CalculateRotation(mousePosition);
            }
        }

        if (Mouse.current.leftButton.wasReleasedThisFrame)
            EndDrag();
    }

    private void LateUpdate()
    {
        if (!enableEditing)
            return;

        if (selectedKneeLeg != null && dragging)
        {
            SolveIK(selectedKneeLeg);
        }
        else if (selectedArm != null && dragging)
        {
            SolveIK(selectedArm);
        }

        UpdateIKPointPositions();
        UpdateMoveHandlePosition();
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

        moveHandleMaterial = new Material(shader);
        moveHandleMaterial.color = moveHandleColor;
        moveHandleMaterial.renderQueue = 4001;
    }

    // --------------------------------
    // GK全体の移動ハンドル
    // --------------------------------

    private void CreateMoveHandle()
    {
        moveHandleObject = new GameObject(
            "GK_Move_Handle_Circle"
        );

        moveHandleLine =
            moveHandleObject.AddComponent<LineRenderer>();

        moveHandleLine.positionCount = 65;
        moveHandleLine.loop = true;
        moveHandleLine.useWorldSpace = true;
        moveHandleLine.material = moveHandleMaterial;

        moveHandleLine.startColor = moveHandleColor;
        moveHandleLine.endColor = moveHandleColor;

        moveHandleLine.startWidth = moveHandleLineWidth;
        moveHandleLine.endWidth = moveHandleLineWidth;

        moveHandleLine.numCapVertices = 4;
        moveHandleLine.numCornerVertices = 4;
    }

    private Vector3 GetMoveHandleCenter()
    {
        Vector3 center;

        if (hipBone != null)
            center = hipBone.position;
        else if (movementRoot != null)
            center = movementRoot.position;
        else
            center = transform.position;

        center += Vector3.up * moveHandleHeightOffset;

        if (targetCamera != null)
            center -= targetCamera.transform.forward * moveHandleForwardOffset;

        return center;
    }

    private void UpdateMoveHandlePosition()
    {
        if (moveHandleLine == null || targetCamera == null)
            return;

        Vector3 center = GetMoveHandleCenter();

        Vector3 screenCenter =
            targetCamera.WorldToScreenPoint(center);

        if (screenCenter.z <= 0f)
        {
            moveHandleLine.enabled = false;
            return;
        }

        moveHandleLine.enabled = enableEditing;

        float worldRadius =
            GetPointWorldSize(screenCenter.z) *
            moveHandleRadiusPixels / pointSizePixels;

        Vector3 cameraRight =
            targetCamera.transform.right;

        Vector3 cameraUp =
            targetCamera.transform.up;

        for (int i = 0; i < 65; i++)
        {
            float angle = (i / 64f) * Mathf.PI * 2f;

            Vector3 offset =
                cameraRight * Mathf.Cos(angle) * worldRadius +
                cameraUp * Mathf.Sin(angle) * worldRadius;

            moveHandleLine.SetPosition(i, center + offset);
        }

        float width = Mathf.Max(
            moveHandleLineWidth,
            worldRadius * 0.035f
        );

        moveHandleLine.startWidth = width;
        moveHandleLine.endWidth = width;
    }

    private bool TrySelectMoveHandle(Vector2 mousePosition)
    {
        if (moveHandleLine == null ||
            !moveHandleLine.enabled)
            return false;

        Vector3 center = GetMoveHandleCenter();

        Vector3 centerScreen =
            targetCamera.WorldToScreenPoint(center);

        if (centerScreen.z <= 0f)
            return false;

        float distanceFromCenter = Vector2.Distance(
            mousePosition,
            new Vector2(centerScreen.x, centerScreen.y)
        );

        if (distanceFromCenter >
            moveHandleRadiusPixels + moveHandleClickDistance)
            return false;

        if (movementRoot == null)
            movementRoot = transform;

        movingBody = true;
        dragging = true;

        selectedArm = null;
        selectedKneeLeg = null;
        selectedJoint = null;

        movePlane = new Plane(
            targetCamera.transform.forward,
            center
        );

        Ray ray =
            targetCamera.ScreenPointToRay(mousePosition);

        if (movePlane.Raycast(ray, out float enter))
            previousMoveHit = ray.GetPoint(enter);
        else
            previousMoveHit = center;

        return true;
    }

    private void MoveBody(Vector2 mousePosition)
    {
        if (movementRoot == null)
            return;

        Ray ray =
            targetCamera.ScreenPointToRay(mousePosition);

        if (!movePlane.Raycast(ray, out float enter))
            return;

        Vector3 currentHit = ray.GetPoint(enter);
        Vector3 delta = currentHit - previousMoveHit;

        movementRoot.position += delta;
        previousMoveHit = currentHit;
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

        Debug.Log("黄色い関節ポイント生成数：" + joints.Count);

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

        point.GetComponent<Renderer>().material = pointMaterial;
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
                targetCamera.WorldToScreenPoint(joint.bone.position);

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

            float worldSize = GetPointWorldSize(pointScreen.z);

            joint.point.transform.localScale =
                Vector3.one * worldSize;

            joint.line.SetPosition(0, joint.bone.position);
            joint.line.SetPosition(1, pointWorld);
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
                label + "のIKを作成できません。ボーン名を確認してください。"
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

        point.GetComponent<Renderer>().material = pointMaterial;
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
        selectedKneeLeg = null;

        float closest = ikPointClickDistance;

        CheckIKArm(leftArm, mousePosition, ref closest);
        CheckIKArm(rightArm, mousePosition, ref closest);
        CheckIKArm(leftLeg, mousePosition, ref closest);
        CheckIKArm(rightLeg, mousePosition, ref closest);

        if (selectedArm == null)
            return false;

        selectedJoint = null;
        dragging = true;

        selectedArm.draggingKneePoint = false;

        selectedArm.targetPosition =
            selectedArm.hand.position;

        CaptureIKStartPose(selectedArm);

        selectedArm.dragPlane = new Plane(
            targetCamera.transform.forward,
            selectedArm.hand.position
        );

        Ray ray = targetCamera.ScreenPointToRay(mousePosition);

        if (selectedArm.dragPlane.Raycast(ray, out float enter))
        {
            Vector3 hitPosition = ray.GetPoint(enter);

            selectedArm.dragOffset =
                selectedArm.hand.position - hitPosition;
        }
        else
        {
            selectedArm.dragOffset = Vector3.zero;
        }

        if (selectedArm.label.Contains("足"))
        {
            InitializeLegMoveAxis(selectedArm);

            selectedArm.legDragStartPosition =
                selectedArm.hand.position;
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

        Vector3 displayPosition = arm.hand.position;

        Vector2 screen =
            targetCamera.WorldToScreenPoint(displayPosition);

        float distance = Vector2.Distance(mousePosition, screen);

        if (distance < closest)
        {
            closest = distance;
            selectedArm = arm;
        }
    }

    private void InitializeLegMoveAxis(IKArm leg)
    {
        Transform axisRoot =
            movementRoot != null ? movementRoot : transform;

        leg.legMoveAxis =
            Vector3.ProjectOnPlane(
                axisRoot.right,
                Vector3.up
            ).normalized;

        if (leg.legMoveAxis.sqrMagnitude < 0.0001f)
            leg.legMoveAxis = Vector3.right;
    }

    private void MoveIKTarget(Vector2 mousePosition)
    {
        if (selectedArm == null)
            return;

        Ray ray = targetCamera.ScreenPointToRay(mousePosition);

        if (!selectedArm.dragPlane.Raycast(ray, out float enter))
            return;

        Vector3 hitPosition = ray.GetPoint(enter);

        Vector3 requestedPosition =
            hitPosition + selectedArm.dragOffset;

        if (selectedArm.label.Contains("足"))
        {
            Vector3 delta =
                requestedPosition -
                selectedArm.legDragStartPosition;

            float horizontalDistance =
                Vector3.Dot(
                    delta,
                    selectedArm.legMoveAxis
                );

            if (Mathf.Abs(horizontalDistance) <
                LegReturnSnapDistance)
            {
                selectedArm.targetPosition =
                    selectedArm.legDragStartPosition;
            }
            else
            {
                selectedArm.targetPosition =
                    selectedArm.legDragStartPosition +
                    selectedArm.legMoveAxis * horizontalDistance;
            }
        }
        else
        {
            float smooth =
                Mathf.Clamp01(ikDragSensitivity) *
                (1f - Mathf.Exp(-ikTargetSmoothSpeed * Time.deltaTime));

            selectedArm.targetPosition =
                Vector3.Lerp(
                    selectedArm.targetPosition,
                    requestedPosition,
                    smooth
                );
        }
    }

    // --------------------------------
    // 膝ポイントの直接操作
    // 足先を固定して太もも側を追従させる
    // --------------------------------

    private void BeginKneePoleDrag(
        IKArm leg,
        Vector2 mousePosition)
    {
        if (leg == null || !leg.ready)
            return;

        selectedKneeLeg = leg;
        selectedArm = null;
        selectedJoint = null;

        dragging = true;

        leg.draggingKneePoint = true;

        CaptureIKStartPose(leg);

        // 足先の位置を固定する
        leg.legDragStartPosition =
            leg.hand.position;

        leg.targetPosition =
            leg.hand.position;

        // 膝の現在位置を操作開始位置として保存
        leg.kneePoleStartPosition =
            leg.elbow.position;

        leg.kneePolePosition =
            leg.elbow.position;

        InitializeLegMoveAxis(leg);

        // 膝の位置を基準にマウス操作平面を作る
        leg.dragPlane = new Plane(
            targetCamera.transform.forward,
            leg.elbow.position
        );

        Ray ray =
            targetCamera.ScreenPointToRay(mousePosition);

        if (leg.dragPlane.Raycast(ray, out float enter))
        {
            Vector3 hitPosition = ray.GetPoint(enter);

            leg.dragOffset =
                leg.elbow.position - hitPosition;
        }
        else
        {
            leg.dragOffset = Vector3.zero;
        }
    }

    private void MoveKneePole(Vector2 mousePosition)
    {
        if (selectedKneeLeg == null)
            return;

        IKArm leg = selectedKneeLeg;

        Ray ray =
            targetCamera.ScreenPointToRay(mousePosition);

        if (!leg.dragPlane.Raycast(ray, out float enter))
            return;

        Vector3 hitPosition = ray.GetPoint(enter);

        Vector3 requestedPosition =
            hitPosition + leg.dragOffset;

        Vector3 delta =
            requestedPosition - leg.kneePoleStartPosition;

        // 膝の操作は左右方向だけに限定
        float horizontalDistance =
            Vector3.Dot(delta, leg.legMoveAxis);

        leg.kneePolePosition =
            leg.kneePoleStartPosition +
            leg.legMoveAxis * horizontalDistance;
    }

    // --------------------------------
    // IK開始時のポーズ保存
    // --------------------------------

    private void CaptureIKStartPose(IKArm arm)
    {
        arm.startShoulderPosition = arm.shoulder.position;
        arm.startElbowPosition = arm.elbow.position;

        arm.startShoulderRotation = arm.shoulder.rotation;
        arm.startElbowRotation = arm.elbow.rotation;

        arm.startUpperDirection =
            arm.elbow.position - arm.shoulder.position;

        arm.startLowerDirection =
            arm.hand.position - arm.elbow.position;

        arm.startShoulderAxis =
            arm.shoulder.TransformDirection(
                Vector3.forward
            ).normalized;

        arm.startElbowAxis =
            arm.elbow.TransformDirection(
                Vector3.forward
            ).normalized;

        Vector3 initialDirection =
            (arm.hand.position - arm.shoulder.position).normalized;

        arm.startBendDirection =
            Vector3.ProjectOnPlane(
                arm.startElbowPosition - arm.startShoulderPosition,
                initialDirection
            ).normalized;

        arm.targetShoulderRotation =
            arm.startShoulderRotation;

        arm.targetElbowRotation =
            arm.startElbowRotation;
    }

    // --------------------------------
    // 2ボーンIK
    // --------------------------------

    private void SolveIK(IKArm arm)
    {
        if (arm == null || !arm.ready)
            return;

        if (arm.label.Contains("足"))
        {
            SolveLegIK(arm);
            return;
        }

        SolveArmIK(arm);
    }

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

    // --------------------------------
    // 足専用IK
    // 足先操作と膝ポイント操作で共通使用
    // --------------------------------

    private void SolveLegIK(IKArm leg)
    {
        if (leg == null || !leg.ready || targetCamera == null)
            return;

        // 足先操作中だけ、元の位置に戻ったか判定する
        if (!leg.draggingKneePoint &&
            Vector3.Distance(
                leg.targetPosition,
                leg.legDragStartPosition
            ) < LegReturnSnapDistance)
        {
            leg.targetShoulderRotation =
                leg.startShoulderRotation;

            leg.targetElbowRotation =
                leg.startElbowRotation;

            return;
        }

        Vector3 shoulderPosition =
            leg.startShoulderPosition;

        // 膝操作中は足先の開始位置を固定ターゲットにする
        Vector3 ikTargetPosition =
            leg.draggingKneePoint
            ? leg.legDragStartPosition
            : leg.targetPosition;

        Vector3 depthAxis =
            targetCamera.transform.forward.normalized;

        Vector3 targetOffset =
            ikTargetPosition - shoulderPosition;

        targetOffset =
            Vector3.ProjectOnPlane(
                targetOffset,
                depthAxis
            );

        float distance = targetOffset.magnitude;

        if (distance < 0.001f)
            return;

        float minDistance =
            Mathf.Abs(leg.upperLength - leg.lowerLength)
            + ikArmLengthMargin;

        float maxDistance =
            leg.upperLength + leg.lowerLength
            - ikArmLengthMargin;

        distance = Mathf.Clamp(
            distance,
            minDistance,
            maxDistance
        );

        Vector3 direction = targetOffset.normalized;

        Vector3 bendDirection;

        if (leg.draggingKneePoint)
        {
            // 膝ポイントを動かした方向を曲がる方向として使う
            bendDirection =
                Vector3.ProjectOnPlane(
                    leg.kneePolePosition - shoulderPosition,
                    direction
                );
        }
        else
        {
            // 足先操作では開始時の曲がる方向を維持
            bendDirection =
                Vector3.ProjectOnPlane(
                    leg.startBendDirection,
                    depthAxis
                );
        }

        if (bendDirection.sqrMagnitude < 0.0001f)
        {
            bendDirection =
                Vector3.ProjectOnPlane(
                    leg.startElbowPosition - shoulderPosition,
                    direction
                );
        }

        if (bendDirection.sqrMagnitude < 0.0001f)
        {
            bendDirection =
                Vector3.ProjectOnPlane(
                    targetCamera.transform.up,
                    direction
                );
        }

        if (bendDirection.sqrMagnitude < 0.0001f)
            return;

        bendDirection.Normalize();

        float a = leg.upperLength;
        float b = leg.lowerLength;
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

        if (desiredUpper.sqrMagnitude < 0.0001f)
            return;

        // 太ももの回転
        Quaternion rawThighDelta =
            Quaternion.FromToRotation(
                leg.startUpperDirection.normalized,
                desiredUpper.normalized
            );

        float thighAngle = Quaternion.Angle(
            Quaternion.identity,
            rawThighDelta
        );

        Quaternion thighDelta = rawThighDelta;

        if (thighAngle > legThighRotationLimit)
        {
            thighDelta = Quaternion.Slerp(
                Quaternion.identity,
                rawThighDelta,
                legThighRotationLimit / thighAngle
            );
        }

        leg.targetShoulderRotation =
            thighDelta * leg.startShoulderRotation;

        Vector3 actualUpperDirection =
            thighDelta * leg.startUpperDirection.normalized;

        Vector3 actualElbowPosition =
            shoulderPosition +
            actualUpperDirection * leg.upperLength;

        Vector3 currentLowerDirection =
            thighDelta * leg.startLowerDirection.normalized;

        Vector3 desiredLowerDirection =
            ikTargetPosition - actualElbowPosition;

        desiredLowerDirection =
            Vector3.ProjectOnPlane(
                desiredLowerDirection,
                depthAxis
            );

        if (desiredLowerDirection.sqrMagnitude < 0.0001f)
            return;

        desiredLowerDirection.Normalize();

        // 膝の回転軸は開始時の膝ボーンのローカルZ軸
        Vector3 kneeRotationAxis =
            thighDelta * leg.startElbowAxis;

        if (kneeRotationAxis.sqrMagnitude < 0.0001f)
            return;

        kneeRotationAxis.Normalize();

        // 膝は1軸だけで回転させる
        float kneeAngle = Vector3.SignedAngle(
            currentLowerDirection,
            desiredLowerDirection,
            kneeRotationAxis
        );

        float kneeLimit = Mathf.Min(
            bendSideLimit,
            legKneeRotationLimit
        );

        kneeAngle = Mathf.Clamp(
            kneeAngle,
            -kneeLimit,
            kneeLimit
        );

        Quaternion kneeDelta =
            Quaternion.AngleAxis(
                kneeAngle,
                kneeRotationAxis
            );

        Quaternion elbowBaseRotation =
            thighDelta * leg.startElbowRotation;

        leg.targetElbowRotation =
            kneeDelta * elbowBaseRotation;
    }

    // --------------------------------
    // IKの回転を滑らかに適用
    // --------------------------------

    private void UpdateJointRotations()
    {
        IKArm activeIK = null;

        if (selectedKneeLeg != null)
            activeIK = selectedKneeLeg;
        else if (selectedArm != null)
            activeIK = selectedArm;

        foreach (JointPoint joint in joints)
        {
            if (joint.bone == null)
                continue;

            if (activeIK != null && dragging &&
                joint.bone == activeIK.shoulder)
            {
                joint.bone.rotation =
                    Quaternion.Slerp(
                        joint.bone.rotation,
                        activeIK.targetShoulderRotation,
                        smoothSpeed * Time.deltaTime
                    );

                continue;
            }

            if (activeIK != null && dragging &&
                joint.bone == activeIK.elbow)
            {
                joint.bone.rotation =
                    Quaternion.Slerp(
                        joint.bone.rotation,
                        activeIK.targetElbowRotation,
                        smoothSpeed * Time.deltaTime
                    );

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

    // --------------------------------
    // IKで動かした回転を保存
    // --------------------------------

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

        // 膝（shin）の黄色いポイントならIKの膝操作に切り替える
        if (selectedJoint.bone.name == "lShin")
        {
            BeginKneePoleDrag(leftLeg, mousePosition);
            return;
        }

        if (selectedJoint.bone.name == "rShin")
        {
            BeginKneePoleDrag(rightLeg, mousePosition);
            return;
        }

        selectedArm = null;
        selectedKneeLeg = null;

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

                    previousWorldVector = currentWorldVector;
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

    // --------------------------------
    // ドラッグ終了
    // --------------------------------

    private void EndDrag()
    {
        dragging = false;
        movingBody = false;

        if (selectedKneeLeg != null)
        {
            // 膝ポイント操作で確定したIK回転を保存
            selectedKneeLeg.draggingKneePoint = false;

            SaveIKRotations(selectedKneeLeg);
        }
        else if (selectedArm != null)
        {
            if (selectedArm.label.Contains("足") &&
                Vector3.Distance(
                    selectedArm.targetPosition,
                    selectedArm.legDragStartPosition
                ) < LegReturnSnapDistance)
            {
                RestoreLegStartPose(selectedArm);
            }

            SaveIKRotations(selectedArm);
        }

        selectedJoint = null;
        selectedArm = null;
        selectedKneeLeg = null;
    }

    private void RestoreLegStartPose(IKArm leg)
    {
        if (leg == null)
            return;

        if (leg.shoulder != null)
        {
            leg.shoulder.rotation =
                leg.startShoulderRotation;

            leg.targetShoulderRotation =
                leg.startShoulderRotation;
        }

        if (leg.elbow != null)
        {
            leg.elbow.rotation =
                leg.startElbowRotation;

            leg.targetElbowRotation =
                leg.startElbowRotation;
        }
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

        if (moveHandleLine != null)
            moveHandleLine.enabled = enabled;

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

    // --------------------------------
    // 終了処理
    // --------------------------------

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

        if (moveHandleObject != null)
            Destroy(moveHandleObject);

        if (pointMaterial != null)
            Destroy(pointMaterial);

        if (lineMaterial != null)
            Destroy(lineMaterial);

        if (moveHandleMaterial != null)
            Destroy(moveHandleMaterial);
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