using UnityEngine;

public class FollowBall : MonoBehaviour
{
    [SerializeField] private Rigidbody2D BallRB;
    private Vector2 currentVelocity;

    // Update is called once per frame
    void Update()
    {
        var newPos = new Vector3(Vector2.SmoothDamp(new Vector2(transform.position.x, transform.position.y), BallRB.position, ref currentVelocity, 1f).x, transform.position.y, transform.position.z);
        transform.position = newPos;
    }
}
