#if MOMSESIMSPCL_SCREENCAPTURE && MOMSESIMSPCL_IMAGECONVERSION
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace MomSesImSpcl.Utilities
{
    /// <summary>
    /// Records consecutive frames in Play mode as one contact sheet (PNG, pictures numbered from 0) and their times as text: delay after an input, peak, end, overlap. <br/>
    /// Works with any render pipeline, in the Editor and in builds whose managed code variant includes instrumentation; other builds drop every call. <br/>
    /// Keep the Game view in front and focused. Batch mode has no Game view and no end of frame: there a camera is recorded, late in <c>LateUpdate</c>, after the cameras have moved. <br/>
    /// <i>Needs <c>com.unity.modules.screencapture</c> and <c>com.unity.modules.imageconversion</c>.</i>
    /// </summary>
    /// <remarks>
    /// Performance: for development only. It holds up to 120 pictures in graphics memory and stops the game for a moment when it writes them.
    /// </remarks>
    [AddComponentMenu("")]
    [DefaultExecutionOrder(32000)]
    public sealed class FeelCapture : MonoBehaviour
    {
        /// <summary>
        /// Starts a recording; picture 0 is the frame of this call. Ignored while one runs, so the call may stand in an event that repeats.
        /// </summary>
        /// <param name="frames">Number of pictures, up to 120.</param>
        /// <param name="path">PNG to write, for example Logs/hit.png (in a build below Application.persistentDataPath). The times go beside it as .txt.</param>
        /// <param name="camera">Null: the Game view with its UI, in batch mode Camera.main. A camera: only its picture, without Overlay UI.</param>
        /// <param name="fps">Frame rate to hold while recording, for example 30, 60 or 120: game time moves on by exactly 1 / fps per picture, also when a frame takes longer. 0 leaves the project's setting.</param>
        [Conditional("UNITY_INCLUDE_INSTRUMENTATION")]
        public static void Begin(int frames, string path, Camera camera = null, int fps = 60)
        {
#if UNITY_INCLUDE_INSTRUMENTATION
            if (running)
            {
                return;
            }

            if (Application.isBatchMode && !camera)
            {
                camera = Camera.main;
            }

            running = new GameObject(nameof(FeelCapture)).AddComponent<FeelCapture>();
            DontDestroyOnLoad(running.gameObject);
            var _record = running.Record(Mathf.Clamp(frames, 1, 120), path, camera, fps);

            if (!Application.isBatchMode)
            {
                running.StartCoroutine(_record);
            }
            else
            {
                running.batchRecord = _record;
                _record.MoveNext(); // prepares the buffers; LateUpdate takes the pictures
            }
#endif
        }

        /// <summary>
        /// Notes something at the current picture ("input", "hit"): its number turns yellow and the note stands in the text file.
        /// </summary>
        /// <param name="note">The note.</param>
        [Conditional("UNITY_INCLUDE_INSTRUMENTATION")]
        public static void Mark(string note)
        {
#if UNITY_INCLUDE_INSTRUMENTATION
            if (running && running.count < running.notes.Length)
            {
                running.notes[running.count] += note + " ";
            }
#endif
        }

#if UNITY_INCLUDE_INSTRUMENTATION
        /// <summary>
        /// Longer side of one picture in pixels.
        /// </summary>
        private const int CELL = 480;
        /// <summary>
        /// Size of one dot of the numbers in pixels.
        /// </summary>
        private const int DOT = 4;
        /// <summary>
        /// Digits 0 to 9: five rows each, every row three dots as one octal digit.
        /// </summary>
        private const string DIGITS = "75557262277174771717557117471774757711117575775717";
        /// <summary>
        /// The running recording. A destroyed one equals null, so nothing is left for the next Play session.
        /// </summary>
        private static FeelCapture running;
        /// <summary>
        /// The pictures.
        /// </summary>
        private RenderTexture[] cells = Array.Empty<RenderTexture>();
        /// <summary>
        /// A buffer of twice the size of a picture: shrinking in two steps keeps thin sparks and lines.
        /// </summary>
        private RenderTexture half;
        /// <summary>
        /// Per picture: game time since the start in seconds, and real milliseconds since the frame before.
        /// </summary>
        private Vector2[] times;
        /// <summary>
        /// The notes of <see cref="Mark"/> per picture.
        /// </summary>
        private string[] notes = Array.Empty<string>();
        /// <summary>
        /// Number of pictures taken so far.
        /// </summary>
        private int count;
        /// <summary>
        /// Frame rate limit before the recording.
        /// </summary>
        private int oldFps;
        /// <summary>
        /// VSync setting before the recording.
        /// </summary>
        private int oldVSync;
        /// <summary>
        /// Fixed frame time before the recording.
        /// </summary>
        private float oldCapture;
        /// <summary>
        /// The recording in batch mode, where no coroutine reaches the end of a frame.
        /// </summary>
        private IEnumerator batchRecord;

        /// <summary>
        /// Takes one picture per frame in batch mode.
        /// </summary>
        private void LateUpdate() => this.batchRecord?.MoveNext();

        /// <summary>
        /// Takes the pictures at the end of each frame, then writes the files and removes this object.
        /// </summary>
        private IEnumerator Record(int _Frames, string _Path, Camera _Camera, int _Fps)
        {
            (this.oldFps, this.oldVSync, this.oldCapture) = (Application.targetFrameRate, QualitySettings.vSyncCount, Time.captureDeltaTime);

            // Creating the pictures takes some tenths of a second. Without the fixed step the game would jump over the start of the event.
            if (_Fps > 0)
            {
                (Application.targetFrameRate, QualitySettings.vSyncCount, Time.captureDeltaTime) = (_Fps, 0, 1f / _Fps);
            }

            var _gameView = !_Camera;
            var _size = _gameView ? new Vector2(Screen.width, Screen.height) : new Vector2(_Camera.pixelWidth, _Camera.pixelHeight);
            var _cell = Vector2Int.RoundToInt(_size * (CELL / Mathf.Max(_size.x, _size.y)));
            this.half = RenderTexture.GetTemporary(_cell.x * 2, _cell.y * 2, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            this.cells = new RenderTexture[_Frames];

            for (var _i = 0; _i < _Frames; _i++)
            {
                this.cells[_i] = RenderTexture.GetTemporary(_cell.x, _cell.y, 0);
            }

            (this.times, this.notes) = (new Vector2[_Frames], new string[_Frames]);
            var _start = Time.time;
            var _last = Time.realtimeSinceStartupAsDouble;
            var _endOfFrame = new WaitForEndOfFrame();

            for (; this.count < _Frames; this.count++)
            {
                yield return _endOfFrame;

                if (!_gameView && !_Camera)
                {
                    break; // the camera went away with its scene
                }

                var _now = Time.realtimeSinceStartupAsDouble;
                this.times[this.count] = new Vector2(Time.time - _start, (float)(_now - _last) * 1000f);
                _last = _now;
                var _previous = RenderTexture.active;

                if (_gameView)
                {
                    CopyScreen(this.half);
                }
                else
                {
                    Render(_Camera, this.half);
                }

                Graphics.Blit(this.half, this.cells[this.count]);
                RenderTexture.active = _previous;
            }

            try
            {
                if (this.count > 0)
                {
                    this.Save(Path.GetFullPath(_Path), _cell.x, _cell.y);
                }
            }
            finally
            {
                Destroy(base.gameObject);
            }
        }

        /// <summary>
        /// Copies the finished Game view. By design Unity delivers it upside down on every graphics API except OpenGL.
        /// </summary>
        private static void CopyScreen(RenderTexture _Target)
        {
            var _screen = RenderTexture.GetTemporary(Screen.width, Screen.height, 0);
            ScreenCapture.CaptureScreenshotIntoRenderTexture(_screen);
            var _flip = SystemInfo.graphicsUVStartsAtTop;
            Graphics.Blit(_screen, _Target, new Vector2(1f, _flip ? -1f : 1f), new Vector2(0f, _flip ? 1f : 0f));
            RenderTexture.ReleaseTemporary(_screen);
        }

        /// <summary>
        /// Renders the camera once more with the active render pipeline.
        /// </summary>
        private static void Render(Camera _Camera, RenderTexture _Target)
        {
            var _request = new RenderPipeline.StandardRequest { destination = _Target };

            if (RenderPipeline.SupportsRenderRequest(_Camera, _request))
            {
                RenderPipeline.SubmitRenderRequest(_Camera, _request);
                return;
            }

            var _old = _Camera.targetTexture;
            _Camera.targetTexture = _Target;
            _Camera.Render();
            _Camera.targetTexture = _old;
        }

        /// <summary>
        /// Reads the pictures back and writes both files; only at the end, because waiting for the GPU would disturb the recording.
        /// </summary>
        private void Save(string _Path, int _W, int _H)
        {
            // About as wide as high: a viewer that shrinks a tall strip makes its pictures unreadable.
            int _columns = Mathf.CeilToInt(Mathf.Sqrt(this.count * (float)_H / _W)), _rows = (this.count + _columns - 1) / _columns;
            var _sheet = new Texture2D(_W * _columns, _H * _rows, TextureFormat.RGB24, false);
            var _text = new StringBuilder("picture | game time s | real ms since the frame before (a slow frame shows one line later) | notes\n");

            for (var _i = 0; _i < this.count; _i++)
            {
                int _left = _i % _columns * _W, _bottom = (_rows - 1 - _i / _columns) * _H;
                RenderTexture.active = this.cells[_i];
                _sheet.ReadPixels(new Rect(0, 0, _W, _H), _left, _bottom);
                DrawNumber(_sheet, _i.ToString(), _left, _bottom + _H - 1, this.notes[_i] == null ? Color.white : Color.yellow);
                _text.AppendLine(FormattableString.Invariant($"{_i} | {this.times[_i].x:F3} | {this.times[_i].y:F1} | {this.notes[_i]}"));
            }

            RenderTexture.active = null;
            Directory.CreateDirectory(Path.GetDirectoryName(_Path));
            File.WriteAllBytes(_Path, _sheet.EncodeToPNG());
            File.WriteAllText(Path.ChangeExtension(_Path, ".txt"), _text.ToString());
            Destroy(_sheet);
            UnityEngine.Debug.Log($"FeelCapture: {this.count} frames in {_Path}");
        }

        /// <summary>
        /// Draws a number on black, to the right and downward from the given pixel.
        /// </summary>
        private static void DrawNumber(Texture2D _Sheet, string _Number, int _Left, int _Top, Color _Color)
        {
            for (var _i = 0; _i < 7 * DOT * (_Number.Length * 4 + 1) * DOT; _i++)
            {
                int _x = _i / (7 * DOT), _y = _i % (7 * DOT), _column = _x / DOT - 1, _row = _y / DOT - 1;
                var _lit = _column >= 0 && _column % 4 < 3 && _row >= 0 && _row < 5
                    && (DIGITS[(_Number[_column / 4] - '0') * 5 + _row] - '0' >> 2 - _column % 4 & 1) == 1;
                _Sheet.SetPixel(_Left + _x, _Top - _y, _lit ? _Color : Color.black);
            }
        }

        /// <summary>
        /// Gives the frame rate and the buffers back, also when Play mode ends in the middle.
        /// </summary>
        private void OnDestroy()
        {
            (Application.targetFrameRate, QualitySettings.vSyncCount, Time.captureDeltaTime) = (this.oldFps, this.oldVSync, this.oldCapture);

            foreach (var _cell in this.cells)
            {
                RenderTexture.ReleaseTemporary(_cell);
            }

            RenderTexture.ReleaseTemporary(this.half);
        }
#endif
    }
}
#endif
