using NUnit.Framework;
using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerController : MonoBehaviour
{
    public Rigidbody2D rb;
    private float speed = 2000f;
    private float rot_speed = 1350f;
    private float jumpForce = 250f;

    private float jumpCooldown = 0.25f;
    private float jumpCountdown = 0f;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    // Update is called once per frame
    void Update()
    {
        jumpCountdown += Time.deltaTime;
        CapSpeed();
    }

    public void ApplyAction(Action action)
    {
        var move = action.Move * speed * Time.deltaTime * Vector2.right;
        rb.AddForce(move);

        if (jumpCountdown >= jumpCooldown)
        {
            var force = action.Jump * jumpForce * Vector2.up;
            rb.AddForce(force);
            jumpCountdown = 0f;
        }
        
        float angle = rot_speed * Time.deltaTime * action.Rotate;
        rb.MoveRotation(rb.rotation + angle);
    }

    void CapSpeed()
    {
        float bound = 10f;
        if (Math.Abs(rb.linearVelocityX) > bound)
        {
            float direction = rb.linearVelocityX > 0 ? 1 : -1;
            rb.linearVelocityX = direction * bound;
        } 
    }
}

[Serializable]
public class Action
{
    public int Move;
    public int Rotate;
    public int Jump;

    public Action(int move, int rotate, bool jump)
    {
        Move = move;
        Rotate = rotate;
        Jump = jump ? 1 : 0;
    }

    public Action(int move, int rotate, int jump)
    {
        Move = move;
        Rotate = rotate;
        Jump = jump;
    }

    public static Action RandomAction()
    {
        var rand = new System.Random();
        return new Action(rand.Next(-1, 2), rand.Next(-1, 2), 0);
    }

    public static Action ReadInput(int playerBinds = 0)
    {
        int move = 0;
        int rotate = 0;
        bool jump = false;
        var binds = new List<List<KeyCode>>() 
        {
            new List<KeyCode>()
            {
                KeyCode.A, KeyCode.D, KeyCode.Space, KeyCode.W, KeyCode.S
            },
            new List<KeyCode>()
            {
                KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.Keypad0, KeyCode.UpArrow, KeyCode.DownArrow
            }
        };

        if (Input.GetKey(binds[playerBinds][0]))
        {
            move = -1;
        }
        if (Input.GetKey(binds[playerBinds][1]))
        {
            move = 1;
        }
        if (Input.GetKeyDown(binds[playerBinds][2]))
        {
            jump = true;
        }
        if (Input.GetKey(binds[playerBinds][3]))
        {
            rotate = 1;
        }
        if (Input.GetKey(binds[playerBinds][4]))
        {
            rotate = -1;
        }

        return new Action(move, rotate, jump);
    }

    public string ToJsonString()
    {
        return JsonUtility.ToJson(this);
    }

    public static Action FromJsonString(string jsonString)
    {
        return JsonUtility.FromJson<Action>(jsonString);
    }
}
