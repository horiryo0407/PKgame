using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class BallShooter : MonoBehaviour
{
    [Header("シュート設定")]
    [SerializeField] private Rigidbody ballRigidbody;
    [SerializeField] private Transform aimPoint;
    [SerializeField] private float shootSpeed = 8f;

    [Header("照準設定")]
    [SerializeField] private Transform aimCenter;
    [SerializeField] private float aimMoveSpeed = 3f;
    [SerializeField] private float aimWidth = 3f;
    [SerializeField] private float aimHeight = 2f;

    [Header("リング照準")]
    [SerializeField] private float ringRadius = 0.2f;
    [SerializeField] private float ringWidth = 0.015f;
    [SerializeField] private int ringSegments = 96;
    [SerializeField] private Color ringColor = Color.cyan;

    [Header("リング位置")]
    [SerializeField] private float ringForwardOffset = 0.3f;

    [Header("リングを見るカメラ")]
    [SerializeField] private Camera aimCamera;

    [Header("動作設定")]
    [SerializeField] private bool allowAimControl = true;
    [SerializeField] private bool allowShooting = true;
    [SerializeField] private bool loadSavedAimOnStart = false;
    [SerializeField] private bool saveAimWithEnter = false;

    [Header("連動する演出・対象")]
    [SerializeField] private ShooterKick shooterKick;
    [SerializeField] private GKPoseOnSpace gkPoseOnSpace;
    [SerializeField] private ShooterCameraRig cameraRig;

    [Header("ボールを持つ・離す")]
    [SerializeField] private BallHold ballHold;
    [SerializeField] private float releaseDelay = 0.4f;

    [Header("シーン遷移")]
    [SerializeField] private SceneTransition sceneTransition;

    private bool hasShot;
    private bool aimInputLocked;
    private bool shooterControlEnabled = false;

    private Vector2 aimOffset;
    private Vector2 initialAimOffset;

    private LineRenderer ringRenderer;
    private Transform ringObject;

    private Vector3 initialBallPosition;
    private Quaternion initialBallRotation;
    private bool initialUseGravity;
    private bool initialIsKinematic;
    private CollisionDetectionMode initialCollisionMode;

    private const string AimXKey = "ShotTarget_X";
    private const string AimYKey = "ShotTarget_Y";

    void Start()
    {
        if (ballRigidbody == null)
        {
            Debug.LogError("Ball Rigidbodyが設定されていません。");
            return;
        }

        if (aimPoint == null)
        {
            Debug.LogError("Aim Pointが設定されていません。");
            return;
        }

        if (aimCenter == null)
        {
            Debug.LogError("Aim Centerが設定されていません。");
            return;
        }

        if (cameraRig == null)
        {
            cameraRig = FindAnyObjectByType<ShooterCameraRig>();
        }

        initialBallPosition = ballRigidbody.position;
        initialBallRotation = ballRigidbody.rotation;

        initialUseGravity = ballRigidbody.useGravity;
        initialIsKinematic = ballRigidbody.isKinematic;
        initialCollisionMode = ballRigidbody.collisionDetectionMode;

        if (aimCamera == null)
            aimCamera = Camera.main;

        Vector3 localPos =
            aimCenter.InverseTransformPoint(aimPoint.position);

        aimOffset = new Vector2(localPos.x, localPos.y);

        if (loadSavedAimOnStart)
        {
            if (PlayerPrefs.HasKey(AimXKey) &&
                PlayerPrefs.HasKey(AimYKey))
            {
                aimOffset.x = PlayerPrefs.GetFloat(AimXKey);
                aimOffset.y = PlayerPrefs.GetFloat(AimYKey);

                Debug.Log("保存したシュート位置を読み込みました。");
            }
            else
            {
                Debug.LogWarning("シュート位置の保存データがありません。");
            }
        }

        // ゲーム開始時の照準位置を記録
        initialAimOffset = aimOffset;

        UpdateAimPosition();
        CreateAimRing();

        SetShooterControl(false);

        // ボールを手に持たせる
        if (ballHold != null)
            ballHold.StartHold();
    }

    void Update()
    {
        if (!shooterControlEnabled ||
            hasShot ||
            aimInputLocked ||
            aimPoint == null ||
            aimCenter == null)
        {
            return;
        }

        if (allowAimControl)
        {
            Vector2 input = Vector2.zero;

            if (Gamepad.current != null)
                input = Gamepad.current.leftStick.ReadValue();

            if (Keyboard.current != null)
            {
                if (Keyboard.current.leftArrowKey.isPressed)
                    input.x -= 1f;

                if (Keyboard.current.rightArrowKey.isPressed)
                    input.x += 1f;

                if (Keyboard.current.downArrowKey.isPressed)
                    input.y -= 1f;

                if (Keyboard.current.upArrowKey.isPressed)
                    input.y += 1f;
            }

            input = Vector2.ClampMagnitude(input, 1f);

            aimOffset += input * aimMoveSpeed * Time.deltaTime;

            aimOffset.x = Mathf.Clamp(
                aimOffset.x, -aimWidth, aimWidth);

            aimOffset.y = Mathf.Clamp(
                aimOffset.y, -aimHeight, aimHeight);

            UpdateAimPosition();
        }

        if (saveAimWithEnter &&
            Keyboard.current != null &&
            Keyboard.current.enterKey.wasPressedThisFrame)
        {
            SaveAimPosition();
        }

        if (!allowShooting) return;

        bool shootPressed =
            (Gamepad.current != null &&
             Gamepad.current.buttonSouth.wasPressedThisFrame)
            ||
            (Keyboard.current != null &&
             Keyboard.current.spaceKey.wasPressedThisFrame);

        if (shootPressed)
            Shoot();
    }

    void LateUpdate()
    {
        if (ringObject == null) return;

        if (aimCamera == null)
            aimCamera = Camera.main;

        if (aimCamera != null)
            ringObject.rotation = aimCamera.transform.rotation;
    }

    public void SetShooterControl(bool enabled)
    {
        shooterControlEnabled = enabled;

        Debug.Log("キッカー操作：" + (enabled ? "ON" : "OFF"));
    }

    // エイムリングの表示・非表示
    public void SetAimRingVisible(bool visible)
    {
        if (ringObject != null)
        {
            ringObject.gameObject.SetActive(visible);

            Debug.Log("エイムリング表示状態：" + visible);
        }
        else
        {
            Debug.LogWarning("エイムリングが見つかりません！");
        }
    }

    void UpdateAimPosition()
    {
        Vector3 localPosition = new Vector3(
            aimOffset.x,
            aimOffset.y,
            ringForwardOffset
        );

        aimPoint.position =
            aimCenter.TransformPoint(localPosition);

        if (ringObject != null)
            ringObject.position = aimPoint.position;
    }

    void CreateAimRing()
    {
        GameObject ring = new GameObject("AimRing");

        ring.layer = LayerMask.NameToLayer("AimOnly");

        ringObject = ring.transform;
        ringObject.position = aimPoint.position;
        ringObject.rotation = Quaternion.identity;
        ringObject.localScale = Vector3.one;

        ringRenderer = ring.AddComponent<LineRenderer>();

        ringRenderer.useWorldSpace = false;
        ringRenderer.loop = true;
        ringRenderer.positionCount = ringSegments;

        ringRenderer.startWidth = ringWidth;
        ringRenderer.endWidth = ringWidth;

        ringRenderer.startColor = ringColor;
        ringRenderer.endColor = ringColor;

        ringRenderer.numCornerVertices = 4;
        ringRenderer.numCapVertices = 4;

        Shader shader =
            Shader.Find("Universal Render Pipeline/Unlit");

        if (shader == null)
            shader = Shader.Find("Sprites/Default");

        if (shader != null)
        {
            Material material = new Material(shader);
            material.color = ringColor;
            ringRenderer.material = material;
        }
        else
        {
            Debug.LogError("リング用Shaderが見つかりません。");
        }

        for (int i = 0; i < ringSegments; i++)
        {
            float angle = 2f * Mathf.PI * i / ringSegments;

            float x = Mathf.Cos(angle) * ringRadius;
            float y = Mathf.Sin(angle) * ringRadius;

            ringRenderer.SetPosition(
                i,
                new Vector3(x, y, 0f)
            );
        }

        if (aimCamera != null)
            ringObject.rotation = aimCamera.transform.rotation;

        Debug.Log("エイムリングを生成しました！");
    }

    public void SaveAimPosition()
    {
        PlayerPrefs.SetFloat(AimXKey, aimOffset.x);
        PlayerPrefs.SetFloat(AimYKey, aimOffset.y);

        PlayerPrefs.Save();

        Debug.Log(
            "シュート位置を保存しました！ X：" +
            aimOffset.x + " Y：" + aimOffset.y
        );
    }

    public void Shoot()
    {
        if (!shooterControlEnabled ||
            !allowShooting ||
            hasShot ||
            aimInputLocked ||
            ballRigidbody == null ||
            aimPoint == null)
        {
            return;
        }

        Vector3 direction =
            aimPoint.position - ballRigidbody.position;

        if (direction.sqrMagnitude < 0.0001f)
        {
            return;
        }

        direction.Normalize();

        aimInputLocked = true;
        hasShot = true;
        shooterControlEnabled = false;

        if (ringObject != null)
            ringObject.gameObject.SetActive(false);

        // 1. ボール発射（手を離すタイミングまで待つ）
        StartCoroutine(LaunchBall());

        // 2. キックアニメ
        if (shooterKick != null)
            shooterKick.TriggerKick();

        // 3. GKポーズ移動
        if (gkPoseOnSpace != null)
            gkPoseOnSpace.StartPoseMove();

        // 4. カメラ遷移
        if (cameraRig == null)
            cameraRig = FindAnyObjectByType<ShooterCameraRig>();

        if (cameraRig != null)
            cameraRig.StartKick();
        else
            Debug.LogError("ShooterCameraRigが見つかりません！");

        if (sceneTransition != null)
            sceneTransition.StartTransitionTimer();
        else
            Debug.LogError("SceneTransitionが設定されていません。");
    }

    private IEnumerator LaunchBall()
    {
        yield return new WaitForSeconds(releaseDelay);

        if (ballHold != null)
            ballHold.Release();

        // 手を離した位置から、狙いの位置へ飛ばす
        Vector3 direction =
            aimPoint.position - ballRigidbody.position;

        if (direction.sqrMagnitude < 0.0001f)
            yield break;

        direction.Normalize();

        ballRigidbody.useGravity = false;
        ballRigidbody.isKinematic = false;
        ballRigidbody.collisionDetectionMode =
            CollisionDetectionMode.ContinuousDynamic;
        ballRigidbody.linearVelocity = direction * shootSpeed;
    }

    public void ResetBall()
    {
        StopAllCoroutines();

        if (ballRigidbody == null)
        {
            Debug.LogError("ボールのRigidbodyがありません！");
            return;
        }

        // ボールの描画を一時的に消す
        Renderer[] renderers =
            ballRigidbody.GetComponentsInChildren<Renderer>();

        foreach (Renderer r in renderers)
        {
            r.enabled = false;
        }

        // 物理演算を一時停止
        ballRigidbody.isKinematic = true;
        ballRigidbody.linearVelocity = Vector3.zero;
        ballRigidbody.angularVelocity = Vector3.zero;

        // 強制的に初期位置へ戻す
        ballRigidbody.position = initialBallPosition;
        ballRigidbody.rotation = initialBallRotation;

        ballRigidbody.transform.position = initialBallPosition;
        ballRigidbody.transform.rotation = initialBallRotation;

        Physics.SyncTransforms();

        // 物理設定を元に戻す
        ballRigidbody.useGravity = initialUseGravity;
        ballRigidbody.collisionDetectionMode = initialCollisionMode;
        ballRigidbody.isKinematic = initialIsKinematic;

        ballRigidbody.linearVelocity = Vector3.zero;
        ballRigidbody.angularVelocity = Vector3.zero;
        ballRigidbody.Sleep();

        // ボールを手に持たせる
        if (ballHold != null)
            ballHold.StartHold();

        // 描画を戻す
        foreach (Renderer r in renderers)
        {
            r.enabled = true;
        }

        // シュート状態をリセット
        hasShot = false;
        aimInputLocked = false;

        // 照準を初期位置へ戻す
        aimOffset = initialAimOffset;
        UpdateAimPosition();

        if (ringObject != null)
            ringObject.gameObject.SetActive(true);

        // 次のシュート用に得点判定を解除
        BallGKHitDetector hitDetector =
            ballRigidbody.GetComponent<BallGKHitDetector>();

        if (hitDetector != null)
        {
            hitDetector.ResetForNextShot();
            Debug.Log("得点判定をリセットしました！");
        }
        else
        {
            Debug.LogError("BallGKHitDetectorが見つかりません！");
        }

        // 連動側のリセットもまとめて行う場合
        if (shooterKick != null)
            shooterKick.ResetKick();

        if (gkPoseOnSpace != null)
            gkPoseOnSpace.ResetPoseApplied();

        if (cameraRig != null)
            cameraRig.StartAim();

        // キッカー操作は禁止したまま
        SetShooterControl(false);

        Debug.Log("ボールを強制的に初期位置へ戻しました！");
    }
}