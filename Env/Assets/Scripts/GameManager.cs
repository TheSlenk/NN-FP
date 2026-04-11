using System;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

public class GameManager : MonoBehaviour
{
    [SerializeField] private PlayerController RedPlayer;
    [SerializeField] private PlayerController BluePlayer;
    private BoxCollider2D RedCollider;
    private BoxCollider2D BlueCollider;
    [SerializeField] private Rigidbody2D BallRB;
    [SerializeField] private CircleCollider2D BallCollider;

    [SerializeField] private Transform BlueSpawn;
    [SerializeField] private Transform RedSpawn;
    [SerializeField] private Transform BallSpawn;

    [SerializeField] private BoxCollider2D RedGoal;
    [SerializeField] private BoxCollider2D BlueGoal;

    private State RedCurrentState;
    private State BlueCurrentState;
    private AgentServer red_agent;
    private AgentServer blue_agent;

    private const int WINNING_REWARD = 100;
    private const int LOSING_REWARD = -50;
    private const int TIMEOUT_REWARD = -100;

    private int RedReward = 0;
    private int BlueReward = 0;
    private int done = 0;

    private float roundTime;
    private const float roundLength = 10f;

    private int redScore;
    private int blueScore;

    [SerializeField] private Text redScoreTxt;
    [SerializeField] private Text blueScoreTxt;
    [SerializeField] private Text roundTimeTxt;


    void Start()
    {
        RedCollider = RedPlayer.GetComponent<BoxCollider2D>();
        BlueCollider = BluePlayer.GetComponent<BoxCollider2D>();
        redScore = 0;
        blueScore = 0;
        red_agent = new AgentServer();
        blue_agent = new AgentServer(5001);
        ResetGame();
    }

    void Update()
    {
        var redAction = red_agent.GetAction(RedCurrentState);
        var blueAction = blue_agent.GetAction(BlueCurrentState);

        RedPlayer.ApplyAction(redAction);
        BluePlayer.ApplyAction(blueAction);

        var scorer = WhoScored();
        switch (scorer)
        {
            case Scorer.Red:
                RedReward = WINNING_REWARD;
                BlueReward = LOSING_REWARD;
                redScore += 1;
                done = 1;
                break;
            case Scorer.Blue:
                RedReward = LOSING_REWARD;
                BlueReward = WINNING_REWARD;
                blueScore += 1;
                done = 1;
                break;
            default:
                RedReward = 0;
                BlueReward = 0;
                done = 0;
                break;
        }

        if (RedCollider.IsTouching(BallCollider))
        {
            RedReward += 2;
        }
        if (BlueCollider.IsTouching(BallCollider))
        {
            BlueReward += 2;
        }

        roundTime += Time.deltaTime;
        if (done == 0 && roundTime > roundLength)
        {
            RedReward = TIMEOUT_REWARD;
            BlueReward = TIMEOUT_REWARD;
            done = 1;
        }

        var newRedState = new State(RedPlayer, BluePlayer, BallRB);
        var newBlueState = new State(BluePlayer, RedPlayer, BallRB);

        red_agent.Remember(RedCurrentState, redAction, newRedState, RedReward, done);
        blue_agent.Remember(BlueCurrentState, blueAction, newBlueState, BlueReward, done);

        if (done == 0)
        {
            RedCurrentState = newRedState;
            BlueCurrentState = newBlueState;
        }
        else
        {
            ResetGame();
        }

        UpdateUI();
    }

    private void UpdateUI()
    {
        redScoreTxt.text = redScore.ToString();
        blueScoreTxt.text = blueScore.ToString();
        roundTimeTxt.text = roundTime.ToString("F2");
    }

    private void OnDestroy()
    {
        red_agent.Close();
        blue_agent.Close();
    }

    private Scorer WhoScored()
    {
        bool IsBallInBound(Collider2D net, Collider2D ball)
        {
            Bounds outerBounds = net.bounds;
            Bounds innerBounds = ball.bounds;

            return outerBounds.Contains(innerBounds.min) && outerBounds.Contains(innerBounds.max);
        }

        if (IsBallInBound(RedGoal, BallCollider))
        {
            return Scorer.Blue;
        }
        if (IsBallInBound(BlueGoal, BallCollider))
        {
            return Scorer.Red;
        }

        return Scorer.None;
    }

    private void ResetGame()
    {
        ResetRB(BallRB, BallSpawn);
        ResetRB(RedPlayer.rb, RedSpawn);
        ResetRB(BluePlayer.rb, BlueSpawn);

        RedCurrentState = new State(RedPlayer, BluePlayer, BallRB);
        BlueCurrentState = new State(BluePlayer, RedPlayer, BallRB);
        roundTime = 0f;
    }

    private static void ResetRB(Rigidbody2D rb, Transform spawn)
    {
        rb.linearVelocity = Vector2.zero;
        rb.transform.SetPositionAndRotation(spawn.position, Quaternion.identity);
    }
}

public enum Scorer
{
    Red = 0,
    Blue = 1,
    None = 2
}

[Serializable]
public class State
{
    public Vector2 Position;
    public float Rotation;
    public Vector2 Velocity;
    public Vector2 BallPosition;
    public Vector2 BallVelocity;
    public Vector2 OpponentPosition;

    public State(PlayerController myPlayer, PlayerController otherPlayer, Rigidbody2D ball)
    {
        Position = myPlayer.rb.position;
        Rotation = myPlayer.rb.rotation;
        Velocity = myPlayer.rb.linearVelocity;
        BallPosition = ball.position;
        BallVelocity = ball.linearVelocity;
        OpponentPosition = otherPlayer.rb.position;
    }

    public string ToJsonString()
    {
        return JsonUtility.ToJson(this);
    }
}

public class AgentServer
{
    private const string host = "127.0.0.1";
    private TcpClient client;
    private NetworkStream stream;

    public AgentServer(int port = 5000)
    {
        client = new TcpClient(host, port);
    }

    public Action GetAction(State state)
    {
        var message = new ActionMessage(state).ToJsonString();
        var response = SendMessage(message);
        return Action.FromJsonString(response);
    }

    public void Remember(State currentState, Action action, State nextState, int reward, int done)
    {
        var message = new RememberMessage(currentState, action, nextState, reward, done).ToJsonString();
        SendMessage(message);
    }

    private string SendMessage(string message)
    {
        stream = client.GetStream();

        byte[] data = Encoding.UTF8.GetBytes(message);
        stream.Write(data, 0, data.Length);

        byte[] buffer = new byte[1024];
        int byteRead = stream.Read(buffer, 0, buffer.Length);

        string response = Encoding.UTF8.GetString(buffer, 0, byteRead);
        return response;
    }

    public void Close()
    {
        stream.Close();
        client.Close();
    }
}

[Serializable]
public class ActionMessage
{
    public int Type = 0;
    public State State;

    public ActionMessage(State state)
    {
        State = state;
    }

    public string ToJsonString()
    {
        return JsonUtility.ToJson(this);
    }
}

[Serializable]
public class RememberMessage
{
    public int Type = 1;
    public State State;
    public Action Action;
    public State NextState;
    public int Reward;
    public int Done;

    public RememberMessage(State state, Action action, State nextState, int reward, int done)
    {
        State = state;
        Action = action;
        NextState = nextState;
        Reward = reward;
        Done = done;
    }

    public string ToJsonString()
    {
        return JsonUtility.ToJson(this);
    }
}