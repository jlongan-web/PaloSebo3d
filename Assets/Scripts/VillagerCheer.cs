using UnityEngine;

public class VillagerCheer : MonoBehaviour
{
    public float jumpHeight = 0.25f;
    public float jumpSpeed = 5.5f;

    private Vector3 startPos;
    private float randomOffset;
    private Transform playerTarget;

    void Start()
    {
        startPos = transform.position;
        randomOffset = Random.Range(0f, 6.28f);

        GameObject player = GameObject.Find("Player");
        if (player != null)
            playerTarget = player.transform;
    }

    void Update()
    {
        float bounce = Mathf.Abs(Mathf.Sin(Time.time * jumpSpeed + randomOffset)) * jumpHeight;
        transform.position = startPos + new Vector3(0f, bounce, 0f);

        if (playerTarget != null)
        {
            Vector3 lookTarget = new Vector3(playerTarget.position.x, transform.position.y, playerTarget.position.z);
            transform.LookAt(lookTarget);
        }
    }
}