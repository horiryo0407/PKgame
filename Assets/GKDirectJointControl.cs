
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

    private readonly List<JointPoint> joints =
        new List<JointPoint>();

    private JointPoint selectedJoint;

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
        SetEditing(enableEditing);
    }

    private void Update()
    {
        if (!enableEditing || targetCamera == null)
            return;

        UpdatePointPositions();
        UpdateJointRotations();

        if (Mouse.current == null)
            return;

        Vector2 mousePosition =
            Mouse.current.position.ReadValue();

        if (Mouse.current.leftButton.wasPressedThisFrame)
            TrySelectJoint(mousePosition);

        if (Mouse.current.leftButton.isPressed && dragging)
            CalculateRotation(mousePosition);

        if (Mouse.current.leftButton.wasReleasedThisFrame)
            EndDrag();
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

    private void CreateJointPoints()
    {
        GKBoneHandle[] handles =
            GetComponentsInChildren<GKBoneHandle>(true);

        HashSet<Transform> createdBones =
            new HashSet<Transform>();

        // 既存の8か所を生成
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

        // 左手首 lHand を直接探して生成
        Transform[] allBones =
            GetComponentsInChildren<Transform>(true);

        Transform leftHand = null;

        foreach (Transform bone in allBones)
        {
            if (bone.name == "lHand")
            {
                leftHand = bone;
                break;
            }
        }

        if (leftHand != null)
        {
            if (createdBones.Add(leftHand))
            {
                CreateOnePoint(leftHand);
                Debug.Log("左手首 lHand のポイントを生成しました。");
            }
        }
        else
        {
            Debug.LogWarning(
                "lHand が見つかりません。Hierarchyのボーン名を確認してください。"
            );
        }

        Debug.Log(
            "黄色い操作ポイント生成数：" + joints.Count
        );

        if (joints.Count != 9)
        {
            Debug.LogWarning(
                "操作ポイントが9個ではありません。関節名とGKBoneHandleを確認してください。"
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

        joint.line =
            lineObject.AddComponent<LineRenderer>();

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
                targetCamera.ScreenToWorldPoint(
                    pointScreen
                );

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
        selectedJoint = null;
    }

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

        EndDrag();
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

        if (pointMaterial != null)
            Destroy(pointMaterial);

        if (lineMaterial != null)
            Destroy(lineMaterial);
    }
}
