using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class LiftController : MonoBehaviour
{
    [Header("Kabin (induk semua bagian lift)")]
    public Transform cabin;

    [Header("Pintu (harus anak dari Kabin, posisi di editor = TERTUTUP)")]
    public Transform door;
    public Transform door2;                                   // opsional, bergerak berlawanan
    public Vector3 doorOpenOffset = new Vector3(1f, 0f, 0f);  // arah & jarak geser saat terbuka
    public float doorSpeed = 1.5f;

    [Header("Tuas")]
    public Transform buttonPoint;
    public Transform lever;                // kosong = pakai buttonPoint
    public float buttonRange = 3f;
    public float leverPressDistance = 0.08f;

    [Header("Lantai")]
    public float floorDepth = 8f;
    public int totalStops = 4;
    public float liftSpeed = 2.5f;

    [Header("Zona Masuk Lift")]
    public bool autoZone = true;
    public float zoneShrink = 0.6f;
    public Vector3 manualCenterOffset = new Vector3(0f, 1f, 0f);
    public Vector3 manualSize = new Vector3(2f, 2f, 2f);
    public bool showDebug = true;

    private CharacterController _player;
    private Vector3 _startPos, _door1Closed, _door2Closed;
    private float _doorT;
    private int _currentStop;
    private bool _moving, _canRide = true, _inside, _doorOpen, _nearButton;

    private void Start()
    {
        var pmc = FindAnyObjectByType<TambangEmas.PlayerMinerController>();
        if (pmc != null) _player = pmc.GetComponent<CharacterController>();

        _startPos = cabin.position;
        if (door != null) _door1Closed = door.localPosition;
        if (door2 != null) _door2Closed = door2.localPosition;
        _doorT = 0f;
        ApplyDoor();
    }

    private Bounds GetZone()
    {
        if (autoZone && cabin != null)
        {
            var rs = cabin.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                Vector3 c = new Vector3(b.center.x, b.min.y + 1.1f, b.center.z);
                Vector3 s = new Vector3(b.size.x * zoneShrink, 2.2f, b.size.z * zoneShrink);
                return new Bounds(c, s);
            }
        }
        return new Bounds(cabin.position + manualCenterOffset, manualSize);
    }

    private float DistanceToButton()
    {
        Vector3 p = _player.transform.position;
        var r = buttonPoint.GetComponentInChildren<Renderer>();
        if (r != null) return Vector3.Distance(p, r.bounds.ClosestPoint(p));
        return Vector3.Distance(p, buttonPoint.position);
    }

    private void Update()
    {
        if (_player == null || cabin == null) return;
        var kb = Keyboard.current;

        _nearButton = buttonPoint != null && DistanceToButton() <= buttonRange;
        if (kb != null && !_moving && _nearButton && kb.eKey.wasPressedThisFrame)
            StartCoroutine(ToggleDoor());

        bool inside = GetZone().Contains(_player.transform.position + Vector3.up * 0.9f);
        if (inside && !_inside)
        {
            _inside = true;
            if (_canRide && _doorOpen && !_moving) StartCoroutine(Ride());
        }
        else if (!inside && _inside)
        {
            _inside = false;
            if (!_moving) _canRide = true;
        }
    }

    private void OnGUI()
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = 26, alignment = TextAnchor.MiddleCenter };
        style.normal.textColor = Color.white;

        string t = null;
        if (!_moving)
        {
            if (_nearButton) t = _doorOpen ? "Press [E] to close elevator door" : "Press [E] to open elevator door";
            else if (_inside && !_doorOpen) t = "Open the door using the outside lever first";
        }
        if (t != null) GUI.Label(new Rect(0, Screen.height - 130, Screen.width, 60), t, style);

        if (showDebug)
        {
            var small = new GUIStyle(GUI.skin.label) { fontSize = 20 };
            small.normal.textColor = Color.yellow;
            GUI.Label(new Rect(20, 20, 900, 30),
                "Elevator | zone: " + (_inside ? "INSIDE" : "outside") +
                " | door: " + (_doorOpen ? "open" : "closed") +
                " | floor: " + _currentStop, small);
        }
    }

    private IEnumerator ToggleDoor()
    {
        _moving = true;
        yield return PressLever();
        yield return MoveDoor(!_doorOpen);
        _moving = false;
    }

    private IEnumerator Ride()
    {
        _moving = true;
        _canRide = false;

        yield return MoveDoor(false);

        _currentStop = (_currentStop + 1) % totalStops;
        Vector3 target = _startPos + Vector3.down * floorDepth * _currentStop;

        while (Vector3.Distance(cabin.position, target) > 0.01f)
        {
            Vector3 before = cabin.position;
            cabin.position = Vector3.MoveTowards(before, target, liftSpeed * Time.deltaTime);
            _player.Move(cabin.position - before);
            yield return null;
        }
        cabin.position = target;

        yield return MoveDoor(true);
        _moving = false;
    }

    private IEnumerator PressLever()
    {
        Transform l = lever != null ? lever : buttonPoint;
        if (l == null) yield break;

        Vector3 start = l.position;
        Vector3 down = start + Vector3.down * leverPressDistance;
        for (float t = 0f; t < 1f; t += Time.deltaTime * 5f) { l.position = Vector3.Lerp(start, down, t); yield return null; }
        l.position = down;
        yield return new WaitForSeconds(0.1f);
        for (float t = 0f; t < 1f; t += Time.deltaTime * 5f) { l.position = Vector3.Lerp(down, start, t); yield return null; }
        l.position = start;
    }

    private IEnumerator MoveDoor(bool open)
    {
        float target = open ? 1f : 0f;
        float dist = Mathf.Max(0.01f, doorOpenOffset.magnitude);
        while (!Mathf.Approximately(_doorT, target))
        {
            _doorT = Mathf.MoveTowards(_doorT, target, doorSpeed * Time.deltaTime / dist);
            ApplyDoor();
            yield return null;
        }
        _doorOpen = open;
    }

    private void ApplyDoor()
    {
        if (door != null) door.localPosition = _door1Closed + doorOpenOffset * _doorT;
        if (door2 != null) door2.localPosition = _door2Closed - doorOpenOffset * _doorT;
    }

    private void OnDrawGizmos()
    {
        if (cabin == null) return;
        Bounds z = GetZone();
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(z.center, z.size);
    }
}