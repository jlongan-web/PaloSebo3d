using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class PaloSeboClimber : MonoBehaviour
{
    // Persists across scene reloads so Stage 1 -> 2 -> 3 progresses seamlessly
    public static int currentStage = 1;

    [Header("Stage Progression & Pole Objects")]
    public Transform bambooPole;          // Drag PoleRoot here
    public Transform prizeBag;            // Drag PrizeBag here
    public GameObject greaseZone2;        // Optional: 2nd grease zone (active on Medium & Hard)
    public GameObject greaseZone3;        // Optional: 3rd grease zone (active on Hard)
    public TMP_Text stageText;            // Optional: HUD text showing "STAGE 1: EASY"
    public TMP_Text actionButtonText;     // Drag RestartButton here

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
    public AudioSource bgMusicSource;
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
    private bool wonCurrentStage = false;

    private float windTimer = 4f;
    private float activeWindDir = 0f;

    private Animator playerAnim;
    private float climbAnimTimer = 0f;

    // Stores initial pole Y scale so Stage 2 & 3 scale proportionally
    private static float basePoleScaleY = -1f;
    private static float baseGoalHeight = -1f;

    void Start()
    {
        startY = transform.position.y;
        targetY = startY;
        currentGrip = maxGrip;
        poleRadius = Mathf.Abs(transform.position.z);

        playerAnim = GetComponentInChildren<Animator>();

        ConfigureStageDifficulty();

        if (gripSlider != null)
        {
            gripSlider.maxValue = maxGrip;
            gripSlider.value = currentGrip;
        }

        if (windAlertText != null)
            windAlertText.text = "";

        if (endGamePanel != null)
            endGamePanel.SetActive(false);

        // Show Start Menu only on Stage 1; Stages 2 & 3 launch right into action
        if (startMenuPanel != null && currentStage == 1)
        {
            startMenuPanel.SetActive(true);
            Time.timeScale = 0f;
        }
        else
        {
            if (startMenuPanel != null) startMenuPanel.SetActive(false);
            Time.timeScale = 1f;
            if (bgMusicSource != null && !bgMusicSource.isPlaying)
                bgMusicSource.Play();
        }

        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
    }

    void ConfigureStageDifficulty()
    {
        if (baseGoalHeight < 0f) baseGoalHeight = goalHeight;
        if (bambooPole != null && basePoleScaleY < 0f)
            basePoleScaleY = bambooPole.localScale.y;

        string stageLabel = "STAGE 1: EASY";
        float heightMultiplier = 1.0f;

        if (currentStage == 1)
        {
            stageLabel = "STAGE 1: EASY";
            heightMultiplier = 1.0f;      // 20m
            timeRemaining = 45f;
            windPushSpeed = 35f;
            windInterval = 7f;
            if (greaseZone2 != null) greaseZone2.SetActive(false);
            if (greaseZone3 != null) greaseZone3.SetActive(false);
        }
        else if (currentStage == 2)
        {
            stageLabel = "STAGE 2: MEDIUM";
            heightMultiplier = 1.6f;      // 32m
            timeRemaining = 55f;
            windPushSpeed = 45f;
            windInterval = 5.5f;
            if (greaseZone2 != null) greaseZone2.SetActive(true);
            if (greaseZone3 != null) greaseZone3.SetActive(false);
        }
        else
        {
            stageLabel = "STAGE 3: HARD";
            heightMultiplier = 2.25f;     // 45m
            timeRemaining = 65f;
            windPushSpeed = 55f;
            windInterval = 4.5f;
            if (greaseZone2 != null) greaseZone2.SetActive(true);
            if (greaseZone3 != null) greaseZone3.SetActive(true);
        }

        goalHeight = Mathf.Round(baseGoalHeight * heightMultiplier);

        // Stretch the bamboo pole taller
        if (bambooPole != null)
        {
            Vector3 scale = bambooPole.localScale;
            scale.y = basePoleScaleY * heightMultiplier;
            bambooPole.localScale = scale;
        }

        // Snap PrizeBag directly onto the top tip of the pole (20m / 32m / 45m)
        if (prizeBag != null)
        {
            prizeBag.position = new Vector3(0f, goalHeight, 0f);
        }

        if (stageText != null)
            stageText.text = stageLabel;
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
        UpdateAnimation();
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
            climbAnimTimer = 0f;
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
            climbAnimTimer = 0.35f;

            if (sfxSource != null && climbClip != null)
                sfxSource.PlayOneShot(climbClip);
        }
        else
        {
            targetY -= slipPenalty;
            currentGrip -= gripDrainPerClimb * 0.5f;
            climbAnimTimer = 0f;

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
        wonCurrentStage = won;

        if (playerAnim != null) playerAnim.SetBool("IsClimbing", false);
        if (windAlertText != null) windAlertText.text = "";

        if (bgMusicSource != null)
            bgMusicSource.Stop();

        if (sfxSource != null)
        {
            AudioClip endClip = won ? winClip : loseClip;
            if (endClip != null) sfxSource.PlayOneShot(endClip);
        }

        if (endGamePanel != null)
        {
            endGamePanel.SetActive(true);

            if (won && currentStage < 3)
            {
                if (resultText != null)
                {
                    resultText.text = $"STAGE {currentStage} CLEAR!";
                    resultText.color = Color.green;
                }
                if (reasonText != null)
                    reasonText.text = $"{message}\nGet ready for a taller pole!";
                if (actionButtonText != null)
                    actionButtonText.text = "NEXT STAGE";
            }
            else if (won && currentStage >= 3)
            {
                if (resultText != null)
                {
                    resultText.text = "FIESTA CHAMPION!";
                    resultText.color = Color.yellow;
                }
                if (reasonText != null)
                    reasonText.text = "You conquered all 3 Palo-Sebo stages!";
                if (actionButtonText != null)
                    actionButtonText.text = "PLAY AGAIN";
            }
            else
            {
                if (resultText != null)
                {
                    resultText.text = "GAME OVER";
                    resultText.color = Color.red;
                }
                if (reasonText != null)
                    reasonText.text = message;
                if (actionButtonText != null)
                    actionButtonText.text = "TRY AGAIN";
            }
        }
    }

    public void StartGame()
    {
        if (startMenuPanel != null)
            startMenuPanel.SetActive(false);

        Time.timeScale = 1f;

        if (bgMusicSource != null && !bgMusicSource.isPlaying)
            bgMusicSource.Play();
    }

    // Hooked to RestartButton OnClick: advances stage on win, retries on loss, resets after Stage 3
    public void RestartGame()
    {
        if (wonCurrentStage)
        {
            if (currentStage < 3)
                currentStage++;
            else
                currentStage = 1; // Loop back to Stage 1 after beating Hard
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.name == "PrizeBag")
        {
            ShowEndScreen(true, $"Grabbed the prize with {Mathf.CeilToInt(timeRemaining)}s left!");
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