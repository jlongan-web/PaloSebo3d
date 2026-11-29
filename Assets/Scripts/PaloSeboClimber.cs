using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class PaloSeboClimber : MonoBehaviour
{
    [Header("Climbing Settings")]
    public float climbStepHeight = 0.65f;
    public float smoothClimbSpeed = 12f;
    public float gravitySlideSpeed = 1.0f;
    public float slipPenalty = 0.6f;

    [Header("Grip & Stamina")]
    public float maxGrip = 100f;
    public float currentGrip;
    public float gripDrainPerClimb = 3.0f;
    public float gripRegenRate = 40f;
    public float exhaustedSlideSpeed = 3.0f;

    [Header("Wind Balance Mechanic")]
    public float windInterval = 7f;
    public float windDuration = 3.5f;
    public float windPushSpeed = 35f;
    public float counterLeanSpeed = 65f;
    public float maxSafeAngle = 55f;

    [Header("HUD UI")]
    public Slider gripSlider;
    public TMP_Text heightText;
    public TMP_Text timerText;
    public TMP_Text windAlertText;
    public float timeRemaining = 45f;
    public float goalHeight = 20f;

    [Header("Menus & End Game UI")]
    public GameObject startMenuPanel;
    public GameObject endGamePanel;
    public TMP_Text resultText;
    public TMP_Text reasonText;

    [Header("Audio")]
    public AudioSource sfxSource;
    public AudioClip climbClip;
    public AudioClip slipClip;
    public AudioClip winClip;
    public AudioClip loseClip;

    [Header("Camera Follow")]
    public Transform cameraTransform;
    public Vector3 cameraOffset = new Vector3(0f, 2.5f, -6.5f);

    private float targetY;
    private float startY;
    private float poleRadius = 0.45f;
    private float currentAngle = 0f;
    private KeyCode lastClimbKey = KeyCode.None;
    private bool isFinished = false;
    private bool isResting = false;
    private bool inGreasePatch = false;

    private float windTimer = 4f;
    private float activeWindDir = 0f;

    private Animator playerAnim;         // <-- NEW: Reference to Character 01's Animator
    private float climbAnimTimer = 0f;   // <-- NEW: Keeps climbing animation smooth between A/D taps

    void Start()
    {
        startY = transform.position.y;
        targetY = startY;
        currentGrip = maxGrip;
        poleRadius = Mathf.Abs(transform.position.z);

        playerAnim = GetComponentInChildren<Animator>(); // <-- NEW: Grab Animator on child Character 01

        if (gripSlider != null)
        {
            gripSlider.maxValue = maxGrip;
            gripSlider.value = currentGrip;
        }

        if (windAlertText != null)
            windAlertText.text = "";

        if (endGamePanel != null)
            endGamePanel.SetActive(false);

        if (startMenuPanel != null)
        {
            startMenuPanel.SetActive(true);
            Time.timeScale = 0f;
        }
        else
        {
            Time.timeScale = 1f;
        }

        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
    }

    void Update()
    {
        if (isFinished || Time.timeScale == 0f) return;

        UpdateTimer();
        HandleWind();
        HandleResting();
        HandleClimbingInput();
        ApplyGreaseGravity();
        MoveAndRotateAroundPole();
        UpdateAnimation();               // <-- NEW: Updates IsClimbing state every frame
        FollowCamera();
        UpdateHUD();
    }

    void UpdateTimer()
    {
        timeRemaining -= Time.deltaTime;
        if (timeRemaining <= 0f)
        {
            timeRemaining = 0f;
            ShowEndScreen(false, "Time ran out!");
        }
    }

    void HandleWind()
    {
        windTimer -= Time.deltaTime;

        if (activeWindDir == 0f)
        {
            if (windTimer <= 0f)
            {
                activeWindDir = (Random.value > 0.5f) ? 1f : -1f;
                windTimer = windDuration;
            }
        }
        else
        {
            currentAngle += activeWindDir * windPushSpeed * Time.deltaTime;

            if (windTimer <= 0f)
            {
                activeWindDir = 0f;
                windTimer = windInterval;
            }
        }

        if (Input.GetKey(KeyCode.Q))
            currentAngle -= counterLeanSpeed * Time.deltaTime;
        if (Input.GetKey(KeyCode.E))
            currentAngle += counterLeanSpeed * Time.deltaTime;

        if (activeWindDir == 0f && !Input.GetKey(KeyCode.Q) && !Input.GetKey(KeyCode.E))
        {
            currentAngle = Mathf.MoveTowards(currentAngle, 0f, 15f * Time.deltaTime);
        }

        if (Mathf.Abs(currentAngle) >= maxSafeAngle)
        {
            ShowEndScreen(false, "Blown off balance by the wind!");
        }
    }

    void HandleResting()
    {
        if (Input.GetKey(KeyCode.Space))
        {
            isResting = true;
            climbAnimTimer = 0f;         // <-- NEW: Immediately stop climb animation while resting
            currentGrip += gripRegenRate * Time.deltaTime;
            currentGrip = Mathf.Clamp(currentGrip, 0f, maxGrip);
        }
        else
        {
            isResting = false;
        }
    }

    void HandleClimbingInput()
    {
        if (isResting || currentGrip <= 0f) return;

        bool pressedLeft = Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow);
        bool pressedRight = Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow);

        if (pressedLeft)
            ProcessClimbStep(KeyCode.A);
        else if (pressedRight)
            ProcessClimbStep(KeyCode.D);
    }

    void ProcessClimbStep(KeyCode keyPressed)
    {
        float greaseMultiplier = inGreasePatch ? 1.8f : 1.0f;

        if (keyPressed != lastClimbKey)
        {
            targetY += climbStepHeight * (inGreasePatch ? 0.65f : 1.0f);
            currentGrip -= gripDrainPerClimb * greaseMultiplier;
            currentGrip = Mathf.Max(0f, currentGrip);
            lastClimbKey = keyPressed;
            climbAnimTimer = 0.35f;      // <-- NEW: Play climbing animation for 0.35s per valid step

            if (sfxSource != null && climbClip != null)
                sfxSource.PlayOneShot(climbClip);
        }
        else
        {
            targetY -= slipPenalty;
            currentGrip -= gripDrainPerClimb * 0.5f;
            climbAnimTimer = 0f;         // <-- NEW: Cancel climb animation if player slips

            if (sfxSource != null && slipClip != null)
                sfxSource.PlayOneShot(slipClip);
        }
    }

    void ApplyGreaseGravity()
    {
        if (targetY > startY)
        {
            float slideRate = (currentGrip <= 0f) ? exhaustedSlideSpeed : gravitySlideSpeed;
            if (inGreasePatch) slideRate *= 2.2f;

            targetY -= slideRate * Time.deltaTime;
            targetY = Mathf.Max(startY, targetY);
        }
    }

    void MoveAndRotateAroundPole()
    {
        float currentY = Mathf.Lerp(transform.position.y, targetY, Time.deltaTime * smoothClimbSpeed);
        float rad = currentAngle * Mathf.Deg2Rad;

        float newX = Mathf.Sin(rad) * poleRadius;
        float newZ = -Mathf.Cos(rad) * poleRadius;

        transform.position = new Vector3(newX, currentY, newZ);
        transform.rotation = Quaternion.Euler(0f, -currentAngle, 0f);
    }

    // <-- NEW: Drives PlayerAnimator's IsClimbing boolean
    void UpdateAnimation()
    {
        if (playerAnim == null) return;

        if (climbAnimTimer > 0f)
            climbAnimTimer -= Time.deltaTime;

        bool isClimbing = climbAnimTimer > 0f && !isResting && currentGrip > 0f;
        playerAnim.SetBool("IsClimbing", isClimbing);
    }

    void FollowCamera()
    {
        if (cameraTransform != null)
        {
            Vector3 desiredPos = new Vector3(0f, transform.position.y, 0f) + cameraOffset;
            cameraTransform.position = Vector3.Lerp(cameraTransform.position, desiredPos, Time.deltaTime * 8f);
            cameraTransform.LookAt(new Vector3(0f, transform.position.y + 1.2f, 0f));
        }
    }

    void UpdateHUD()
    {
        if (gripSlider != null)
            gripSlider.value = currentGrip;

        if (heightText != null)
        {
            float currentMeters = Mathf.Max(0f, transform.position.y - startY);
            heightText.text = $"Height: {currentMeters:F1}m / {goalHeight}m";
        }

        if (timerText != null)
            timerText.text = $"Time: {Mathf.CeilToInt(timeRemaining)}s";

        if (windAlertText != null)
        {
            if (activeWindDir > 0f)
                windAlertText.text = "WIND RIGHT >>> (Hold Q!)";
            else if (activeWindDir < 0f)
                windAlertText.text = "<<< WIND LEFT (Hold E!)";
            else
                windAlertText.text = inGreasePatch ? "SLIPPERY GREASE ZONE!" : "";
        }
    }

    void ShowEndScreen(bool won, string message)
    {
        isFinished = true;
        if (playerAnim != null) playerAnim.SetBool("IsClimbing", false); // <-- NEW: Stop climbing on win/lose
        if (windAlertText != null) windAlertText.text = "";

        if (sfxSource != null)
        {
            AudioClip endClip = won ? winClip : loseClip;
            if (endClip != null) sfxSource.PlayOneShot(endClip);
        }

        if (endGamePanel != null)
        {
            endGamePanel.SetActive(true);
            if (resultText != null)
            {
                resultText.text = won ? "VICTORY!" : "GAME OVER";
                resultText.color = won ? Color.green : Color.red;
            }
            if (reasonText != null)
                reasonText.text = message;
        }
    }

    public void StartGame()
    {
        if (startMenuPanel != null)
            startMenuPanel.SetActive(false);
        Time.timeScale = 1f;
    }

    public void RestartGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.name == "PrizeBag")
        {
            ShowEndScreen(true, $"You grabbed the prize with {Mathf.CeilToInt(timeRemaining)}s left!");
        }
        else if (other.CompareTag("Grease"))
        {
            inGreasePatch = true;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Grease"))
        {
            inGreasePatch = false;
        }
    }
}