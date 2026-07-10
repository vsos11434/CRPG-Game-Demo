using UnityEngine;

public class CursorManager : MonoBehaviour
{
    public static CursorManager Instance { get; private set; }

    [SerializeField] private CursorData _defaultCursor;

    private CursorData _currentData;
    private int _currentFrame;
    private float _frameTimer;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    private void Start()
    {
        SetCursor(_defaultCursor);
    }

    public void SetCursor(CursorData newData)
    {
        if (newData == null) newData = _defaultCursor;
        if (_currentData == newData) return;
        _currentData = newData;
        _currentFrame = 0;
        _frameTimer = 0f;

        ApplyHardwareCursor(_currentData.frames[0], _currentData.hotSpot);
    }

    private void Update()
    {
        if (_currentData != null && _currentData.IsAnimated)
        {
            _frameTimer += Time.unscaledDeltaTime; if (_frameTimer >= 1f / _currentData.frameRate)
            {
                _frameTimer = 0f;
                _currentFrame = (_currentFrame + 1) % _currentData.frames.Length;
                ApplyHardwareCursor(_currentData.frames[_currentFrame], _currentData.hotSpot);
            }
        }
    }

    private void ApplyHardwareCursor(Texture2D tex, Vector2 hot)
    {
        Cursor.SetCursor(tex, hot, CursorMode.Auto);
    }
}