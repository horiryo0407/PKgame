using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public partial class GKDirectJointControl : MonoBehaviour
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

    [Header("腕のIK可動域")]
    public float armShoulderLimit = 90f;

    [Range(0f, 45f)]
    public float armShoulderDownLimit = 10f;

    public float armElbowLimit = 140f;

    [Header("足のIK可動域")]
    [Range(1f, 180f)]
    public float legThighRotationLimit = 75f;

    [Range(1f, 180f)]
    public float legKneeRotationLimit = 120f;

    [Header("手首・足先IK設定")]
    public float ikPointClickDistance = 35f;
    public float ikDragSensitivity = 1f;

    [Range(1f, 30f)]
    public float ikTargetSmoothSpeed = 12f;

    public float ikArmLengthMargin = 0.02f;

    [Header("GK全体の移動ハンドル")]
    public Transform movementRoot;
    public float moveHandleRadiusPixels = 38f;
    public float moveHandleClickDistance = 18f;
    public float moveHandleLineWidth = 0.012f;
    public Color moveHandleColor = Color.cyan;

    [Header("移動円の位置調整")]
    public float moveHandleHeightOffset = 0.2f;
    public float moveHandleForwardOffset = 0.2f;

    private const float LegReturnSnapDistance = 0.05f;

    // --------------------------------
    // GK操作ポイント専用レイヤー
    // --------------------------------

    private int operationLayer = -1;

    private void SetOperationLayer(GameObject obj)
    {
        if (obj == null)
            return;

        if (operationLayer == -1)
        {
            operationLayer =
                LayerMask.NameToLayer("GKOperation");

            if (operationLayer == -1)
            {
                Debug.LogError(
                    "GKOperationレイヤーがありません。UnityのLayersに追加してください。"
                );

                return;
            }
        }

        obj.layer = operationLayer;

        foreach (Transform child in obj.transform)
        {
            SetOperationLayer(child.gameObject);
        }
    }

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

        SetOperationLayer(moveHandleObject);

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
            center -= targetCamera.transform.forward *
                moveHandleForwardOffset;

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

        SetOperationLayer(point);

        Collider col = point.GetComponent<Collider>();

        if (col != null)
            Destroy(col);

        point.GetComponent<Renderer>().material = pointMaterial;
        joint.point = point;

        GameObject lineObject = new GameObject(
            "YellowPointLine_" + bone.name
        );

        SetOperationLayer(lineObject);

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

        SetOperationLayer(point);

        Collider col = point.GetComponent<Collider>();

        if (col != null)
            Destroy(col);

        point.GetComponent<Renderer>().material = pointMaterial;
        arm.point = point;

        GameObject lineObject = new GameObject(
            "IKLine_" + label
        );

        SetOperationLayer(lineObject);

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

        leg.legDragStartPosition =
            leg.hand.position;

        leg.targetPosition =
            leg.hand.position;

        leg.kneePoleStartPosition =
            leg.elbow.position;

        leg.kneePolePosition =
            leg.elbow.position;

        InitializeLegMoveAxis(leg);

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
    // 操作側のポーズ情報をリセット
    // --------------------------------

    public void ResetControllerPose()
    {
        EndDrag();

        dragging = false;
        movingBody = false;

        selectedJoint = null;
        selectedArm = null;
        selectedKneeLeg = null;

        foreach (JointPoint joint in joints)
        {
            if (joint.bone == null)
                continue;

            joint.startRotation = joint.bone.rotation;
            joint.targetRotation = joint.bone.rotation;

            joint.currentAngle = 0f;
            joint.targetAngle = 0f;
        }

        ResetIKArmPose(leftArm);
        ResetIKArmPose(rightArm);
        ResetIKArmPose(leftLeg);
        ResetIKArmPose(rightLeg);

        Debug.Log("GK操作側の保存ポーズをリセットしました！");
    }

    private void ResetIKArmPose(IKArm arm)
    {
        if (arm == null || !arm.ready)
            return;

        arm.targetPosition = arm.hand.position;

        arm.startShoulderPosition = arm.shoulder.position;
        arm.startElbowPosition = arm.elbow.position;

        arm.startShoulderRotation = arm.shoulder.rotation;
        arm.startElbowRotation = arm.elbow.rotation;

        arm.targetShoulderRotation = arm.shoulder.rotation;
        arm.targetElbowRotation = arm.elbow.rotation;

        arm.draggingKneePoint = false;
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