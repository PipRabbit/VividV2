using System.Collections.Generic;
using UnityEngine;

public class NPCMovement : MonoBehaviour
{
    public Rigidbody2D rb;
    public Animator anim;
    public SpriteRenderer spriteRenderer;

    public Transform[] waypoints;
    public float speed = 2f;
    public float axisTolerance = 0.02f;
    public float minWait = 1.5f;
    public float maxWait = 4f;
    public bool randomOrder = true;
    public float stuckTime = 1.5f;

    public bool movementEnabled = true;
    public bool pauseDuringDialogue = true;
    public bool flipWhenFacingLeft = false;

    public BoxCollider2D walkArea;
    public float gridPadding = 4f;
    public float cellSize = 0.25f;
    public float agentRadius = 0.25f;
    public float clearance = 0.05f;
    public LayerMask obstacleMask = ~0;
    public bool drawGizmos = true;

    private readonly HashSet<string> animParams = new HashSet<string>();

    private Vector2 moveDirection;
    private float moveSpeed;
    private Vector2 lastDirection = Vector2.down;

    private int currentIndex = -1;
    private bool waiting = true;
    private float waitTimer;

    private Vector2 lastCheckedPosition;
    private float stuckTimer;

    private List<Vector2> path;
    private int pathIndex;

    private bool gridBuilt;
    private bool[] walkable;
    private int gridWidth;
    private int gridHeight;
    private Vector2 gridOrigin;

    private Vector2 agentSize;
    private Vector2 colliderOffset;
    private ContactFilter2D filter;
    private readonly Collider2D[] overlapHits = new Collider2D[32];

    private static readonly Vector2Int[] Directions =
    {
        new Vector2Int(1, 0),
        new Vector2Int(-1, 0),
        new Vector2Int(0, 1),
        new Vector2Int(0, -1)
    };

    Vector2 Position => rb != null ? rb.position : (Vector2)transform.position;

    public void SetMovementEnabled(bool value)
    {
        movementEnabled = value;
    }

    [ContextMenu("Rebuild path grid")]
    public void RebuildGrid()
    {
        gridBuilt = false;
        BuildGrid();
    }

    void Awake()
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (anim == null) anim = GetComponentInChildren<Animator>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (anim != null && anim.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter parameter in anim.parameters)
                animParams.Add(parameter.name);
        }
    }

    void Start()
    {
        waitTimer = Random.Range(minWait, maxWait);
        lastCheckedPosition = Position;
    }

    bool IsPaused()
    {
        if (!movementEnabled) return true;

        if (waypoints == null || waypoints.Length == 0) return true;

        if (pauseDuringDialogue && DialogueSystem.instance != null && DialogueSystem.instance.IsOpen)
            return true;

        if (RoomTransitionManager.instance != null && RoomTransitionManager.instance.IsTransitioning)
            return true;

        if (ComputerManager.instance != null && ComputerManager.instance.IsOpen)
            return true;

        return false;
    }

    void Update()
    {
        if (IsPaused())
        {
            moveDirection = Vector2.zero;
            moveSpeed = 0f;
        }
        else if (waiting)
        {
            moveDirection = Vector2.zero;
            moveSpeed = 0f;
            waitTimer -= Time.deltaTime;

            if (waitTimer <= 0f)
                BeginMoving();
        }
        else if (rb == null)
        {
            MoveStep(Time.deltaTime);
            transform.position += (Vector3)(moveDirection * moveSpeed * Time.deltaTime);
        }

        UpdateAnimator();
    }

    void FixedUpdate()
    {
        if (rb == null) return;

        if (IsPaused() || waiting)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        MoveStep(Time.fixedDeltaTime);
        rb.linearVelocity = moveDirection * moveSpeed;
    }

    void MoveStep(float dt)
    {
        if (path == null)
        {
            moveDirection = Vector2.zero;
            moveSpeed = 0f;
            return;
        }

        Vector2 diff = Vector2.zero;
        bool found = false;

        while (pathIndex < path.Count)
        {
            diff = path[pathIndex] - Position;

            if (Mathf.Abs(diff.x) <= axisTolerance && Mathf.Abs(diff.y) <= axisTolerance)
            {
                pathIndex++;
                continue;
            }

            found = true;
            break;
        }

        if (!found)
        {
            BeginWaiting();
            return;
        }

        float remaining;

        if (Mathf.Abs(diff.x) > axisTolerance)
        {
            moveDirection = new Vector2(Mathf.Sign(diff.x), 0f);
            remaining = Mathf.Abs(diff.x);
        }
        else
        {
            moveDirection = new Vector2(0f, Mathf.Sign(diff.y));
            remaining = Mathf.Abs(diff.y);
        }

        moveSpeed = Mathf.Min(speed, remaining / Mathf.Max(dt, 0.0001f));

        CheckIfStuck(dt);
    }

    void BeginWaiting()
    {
        waiting = true;
        moveDirection = Vector2.zero;
        moveSpeed = 0f;
        waitTimer = Random.Range(minWait, maxWait);
        path = null;
    }

    void BeginMoving()
    {
        if (waypoints.Length == 1)
            currentIndex = 0;
        else if (randomOrder)
        {
            int next = currentIndex;

            while (next == currentIndex)
                next = Random.Range(0, waypoints.Length);

            currentIndex = next;
        }
        else
            currentIndex = (currentIndex + 1) % waypoints.Length;

        if (waypoints[currentIndex] == null)
        {
            BeginWaiting();
            return;
        }

        if (!gridBuilt)
            BuildGrid();

        path = FindPath(Position, waypoints[currentIndex].position);

        if (path == null)
        {
            Debug.LogWarning("NPCMovement: no path to waypoint '" + waypoints[currentIndex].name + "'.");
            BeginWaiting();
            return;
        }

        if (path.Count == 0)
        {
            BeginWaiting();
            return;
        }

        pathIndex = 0;
        waiting = false;
        stuckTimer = 0f;
        lastCheckedPosition = Position;
    }

    void CheckIfStuck(float dt)
    {
        if (Vector2.Distance(Position, lastCheckedPosition) > 0.05f)
        {
            stuckTimer = 0f;
            lastCheckedPosition = Position;
            return;
        }

        stuckTimer += dt;

        if (stuckTimer >= stuckTime)
            BeginWaiting();
    }

    void MeasureAgent()
    {
        Collider2D body = null;

        foreach (Collider2D c in GetComponentsInChildren<Collider2D>())
        {
            if (!c.isTrigger)
            {
                body = c;
                break;
            }
        }

        if (body != null)
        {
            Bounds b = body.bounds;
            agentSize = new Vector2(b.size.x, b.size.y);
            colliderOffset = (Vector2)b.center - Position;
        }
        else
        {
            agentSize = Vector2.one * agentRadius * 2f;
            colliderOffset = Vector2.zero;
        }
    }

    bool IsIgnored(Collider2D c)
    {
        if (c == null || c.isTrigger) return true;
        if (c.transform.IsChildOf(transform)) return true;

        Rigidbody2D body = c.attachedRigidbody;
        return body != null && body.bodyType == RigidbodyType2D.Dynamic;
    }

    bool IsBlocked(Vector2 center, Vector2 size)
    {
        int count = Physics2D.OverlapBox(center, size, 0f, filter, overlapHits);

        for (int i = 0; i < count; i++)
        {
            if (!IsIgnored(overlapHits[i]))
                return true;
        }

        return false;
    }

    Bounds GetGridBounds()
    {
        if (walkArea != null)
            return walkArea.bounds;

        Bounds b = new Bounds(Position, Vector3.zero);

        foreach (Transform w in waypoints)
        {
            if (w != null)
                b.Encapsulate(w.position);
        }

        b.Expand(gridPadding * 2f);
        return b;
    }

    void BuildGrid()
    {
        MeasureAgent();

        filter = new ContactFilter2D();
        filter.useTriggers = false;
        filter.SetLayerMask(obstacleMask);

        Bounds area = GetGridBounds();

        gridOrigin = new Vector2(area.min.x, area.min.y);
        gridWidth = Mathf.Max(1, Mathf.CeilToInt(area.size.x / cellSize));
        gridHeight = Mathf.Max(1, Mathf.CeilToInt(area.size.y / cellSize));
        walkable = new bool[gridWidth * gridHeight];

        Vector2 testSize = agentSize + Vector2.one * clearance * 2f;

        for (int y = 0; y < gridHeight; y++)
        {
            for (int x = 0; x < gridWidth; x++)
            {
                Vector2 center = CellToWorld(x, y);
                walkable[x + y * gridWidth] = !IsBlocked(center + colliderOffset, testSize);
            }
        }

        gridBuilt = true;
    }

    Vector2 CellToWorld(int x, int y)
    {
        return gridOrigin + new Vector2((x + 0.5f) * cellSize, (y + 0.5f) * cellSize);
    }

    Vector2Int WorldToCell(Vector2 p)
    {
        int x = Mathf.Clamp(Mathf.FloorToInt((p.x - gridOrigin.x) / cellSize), 0, gridWidth - 1);
        int y = Mathf.Clamp(Mathf.FloorToInt((p.y - gridOrigin.y) / cellSize), 0, gridHeight - 1);
        return new Vector2Int(x, y);
    }

    bool IsWalkable(int x, int y)
    {
        if (x < 0 || y < 0 || x >= gridWidth || y >= gridHeight) return false;
        return walkable[x + y * gridWidth];
    }

    Vector2Int FindNearestWalkable(Vector2Int cell)
    {
        if (IsWalkable(cell.x, cell.y)) return cell;

        int maxRing = Mathf.Max(gridWidth, gridHeight);

        for (int ring = 1; ring < maxRing; ring++)
        {
            for (int dy = -ring; dy <= ring; dy++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                {
                    if (Mathf.Abs(dx) != ring && Mathf.Abs(dy) != ring) continue;

                    if (IsWalkable(cell.x + dx, cell.y + dy))
                        return new Vector2Int(cell.x + dx, cell.y + dy);
                }
            }
        }

        return new Vector2Int(-1, -1);
    }

    float Heuristic(int x, int y, Vector2Int goal)
    {
        return Mathf.Abs(x - goal.x) + Mathf.Abs(y - goal.y);
    }

    List<Vector2> FindPath(Vector2 from, Vector2 to)
    {
        Vector2Int start = FindNearestWalkable(WorldToCell(from));
        Vector2Int goal = FindNearestWalkable(WorldToCell(to));

        if (start.x < 0 || goal.x < 0) return null;

        int total = gridWidth * gridHeight;
        float[] g = new float[total];
        int[] parent = new int[total];
        bool[] closed = new bool[total];

        System.Array.Fill(g, float.MaxValue);
        System.Array.Fill(parent, -1);

        int startIndex = start.x + start.y * gridWidth;
        int goalIndex = goal.x + goal.y * gridWidth;

        g[startIndex] = 0f;

        SortedSet<(float f, int index)> open = new SortedSet<(float f, int index)>();
        open.Add((Heuristic(start.x, start.y, goal), startIndex));

        while (open.Count > 0)
        {
            var current = open.Min;
            open.Remove(current);

            int index = current.index;

            if (closed[index]) continue;
            closed[index] = true;

            if (index == goalIndex) break;

            int cx = index % gridWidth;
            int cy = index / gridWidth;

            foreach (Vector2Int direction in Directions)
            {
                int nx = cx + direction.x;
                int ny = cy + direction.y;

                if (!IsWalkable(nx, ny)) continue;

                int neighbor = nx + ny * gridWidth;

                if (closed[neighbor]) continue;

                float cost = g[index] + 1f;

                if (cost < g[neighbor])
                {
                    g[neighbor] = cost;
                    parent[neighbor] = index;
                    open.Add((cost + Heuristic(nx, ny, goal), neighbor));
                }
            }
        }

        if (goalIndex != startIndex && parent[goalIndex] == -1)
            return null;

        List<Vector2Int> cells = new List<Vector2Int>();

        for (int step = goalIndex; step != -1; step = parent[step])
            cells.Add(new Vector2Int(step % gridWidth, step / gridWidth));

        cells.Reverse();

        List<Vector2> result = new List<Vector2>();

        Vector2 startCenter = CellToWorld(cells[0].x, cells[0].y);
        if (Vector2.Distance(from, startCenter) > axisTolerance)
            result.Add(startCenter);

        for (int i = 1; i < cells.Count; i++)
        {
            bool isLast = i == cells.Count - 1;
            bool turns = !isLast && (cells[i] - cells[i - 1]) != (cells[i + 1] - cells[i]);

            if (isLast || turns)
                result.Add(CellToWorld(cells[i].x, cells[i].y));
        }

        Vector2Int targetCell = WorldToCell(to);
        Vector2 lastPoint = result.Count > 0 ? result[result.Count - 1] : from;

        if (IsWalkable(targetCell.x, targetCell.y) && Vector2.Distance(lastPoint, to) > axisTolerance)
            result.Add(to);

        return result;
    }

    void OnDrawGizmosSelected()
    {
        if (!drawGizmos || !gridBuilt) return;

        Gizmos.color = new Color(1f, 0f, 0f, 0.35f);

        for (int y = 0; y < gridHeight; y++)
        {
            for (int x = 0; x < gridWidth; x++)
            {
                if (!walkable[x + y * gridWidth])
                    Gizmos.DrawCube(CellToWorld(x, y), Vector3.one * cellSize * 0.9f);
            }
        }

        if (path == null) return;

        Gizmos.color = Color.cyan;
        Vector2 previous = Position;

        for (int i = pathIndex; i < path.Count; i++)
        {
            Gizmos.DrawLine(previous, path[i]);
            previous = path[i];
        }
    }

    void UpdateAnimator()
    {
        bool moving = moveDirection.sqrMagnitude > 0.001f && moveSpeed > 0.001f;

        if (moving)
            lastDirection = moveDirection;

        SetFloat("MoveX", moving ? lastDirection.x : 0f);
        SetFloat("MoveY", moving ? lastDirection.y : 0f);
        SetFloat("LastMoveX", lastDirection.x);
        SetFloat("LastMoveY", lastDirection.y);
        SetBool("IsMoving", moving);

        if (flipWhenFacingLeft && spriteRenderer != null && lastDirection.x != 0f)
            spriteRenderer.flipX = lastDirection.x < 0f;
    }

    void SetFloat(string name, float value)
    {
        if (anim != null && animParams.Contains(name))
            anim.SetFloat(name, value);
    }

    void SetBool(string name, bool value)
    {
        if (anim != null && animParams.Contains(name))
            anim.SetBool(name, value);
    }
}