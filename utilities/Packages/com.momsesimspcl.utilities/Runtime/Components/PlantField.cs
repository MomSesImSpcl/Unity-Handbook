using System;
using System.Collections.Generic;
using UnityEngine;

namespace MomSesImSpcl.Utilities
{
    /// <summary>
    /// Side view: remembers per 12.5 cm of ground how far the plants there are bent, for 32 m around the camera. <br/>
    /// Plants read it in their shader as the global texture <c>_PlantField</c>, 256 x 1: x is the bend from -1 to 1 and a little more, y the height of the ground. The pixel of a place is <c>floor(x / 0.125) &amp; 255</c>. <br/>
    /// <i>One per scene.</i>
    /// </summary>
    /// <remarks>
    /// Performance: no allocation apart from the list of characters; safe on hot paths. Every frame it visits the 256 cells once, and up to seven times while something moves, however many plants there are.
    /// </remarks>
    public sealed class PlantField : MonoBehaviour
    {
        #region Types
        /// <summary>
        /// A character that bends plants.
        /// </summary>
        private struct Walker
        {
            #region Fields
            /// <summary>
            /// Its feet.
            /// </summary>
            public Transform Transform;
            /// <summary>
            /// How far it reaches, in meters.
            /// </summary>
            public float Radius;
            #endregion
        }
        #endregion

        #region Constants
        /// <summary>
        /// Number of cells, a power of two. The shader knows it and <see cref="CELL_SIZE"/>.
        /// </summary>
        private const int CELLS = 256;
        /// <summary>
        /// Width of a cell in meters.
        /// </summary>
        private const float CELL_SIZE = 0.125f;
        /// <summary>
        /// Stiffness of a plant that nobody touches: about 1.7 swings per second.
        /// </summary>
        private const float FREE_STIFFNESS = 120;
        /// <summary>
        /// Damping of a plant that nobody touches: two or three swings are seen.
        /// </summary>
        private const float FREE_DAMPING = 0.25f;
        /// <summary>
        /// Stiffness of a plant that somebody pushes.
        /// </summary>
        private const float HELD_STIFFNESS = 400;
        /// <summary>
        /// Damping of a plant that somebody pushes: it follows without swinging.
        /// </summary>
        private const float HELD_DAMPING = 1;
        /// <summary>
        /// Longest step of the simulation in seconds.
        /// </summary>
        private const float LONGEST_STEP = 1 / 60f;
        #endregion

        #region Inspector Fields
        [EditorTooltip("The camera whose surroundings are simulated.")]
        [SerializeField] private Transform cameraTransform;
        #endregion

        #region Fields
        /// <summary>
        /// Id of <c>_PlantField</c>.
        /// </summary>
        private static readonly int fieldId = Shader.PropertyToID("_PlantField");
        /// <summary>
        /// All characters.
        /// </summary>
        private readonly List<Walker> walkers = new();
        /// <summary>
        /// Per cell the bend (x) and the height of the ground (y).
        /// </summary>
        private readonly Vector2[] bend = new Vector2[CELLS];
        /// <summary>
        /// Per cell the speed of the bend.
        /// </summary>
        private readonly float[] speed = new float[CELLS];
        /// <summary>
        /// Per cell the bend that the characters ask for.
        /// </summary>
        private readonly float[] target = new float[CELLS];
        /// <summary>
        /// Per cell the direction of the push, -1 or 1; 0 while nobody is there.
        /// </summary>
        private readonly sbyte[] side = new sbyte[CELLS];
        /// <summary>
        /// Carries <see cref="bend"/> to the shader.
        /// </summary>
        private Texture2D texture;
        /// <summary>
        /// The first cell of the window around the camera.
        /// </summary>
        private int firstCell = int.MinValue;
        #endregion

        #region Properties
        /// <summary>
        /// True while nothing moves: no steps, no upload.
        /// </summary>
        public bool Resting { get; private set; }
        #endregion

        #region Methods
        /// <summary>
        /// Adds a character.
        /// </summary>
        /// <param name="_Feet">Its feet. While the object is inactive it bends nothing; a destroyed one leaves by itself.</param>
        /// <param name="_Radius">How far it bends plants, in meters. 0.6 fits a person.</param>
        public void Add(Transform _Feet, float _Radius) => this.walkers.Add(new Walker { Transform = _Feet, Radius = _Radius });

        /// <summary>
        /// Removes a character.
        /// </summary>
        /// <param name="_Feet">The transform given to <see cref="Add"/>.</param>
        public void Remove(Transform _Feet)
        {
            for (var _i = this.walkers.Count - 1; _i >= 0; _i--)
            {
                if (this.walkers[_i].Transform == _Feet)
                {
                    this.walkers.RemoveAt(_i);
                }
            }
        }

        /// <summary>
        /// Reads the bend of the plants at a place, as the shader sees it.
        /// </summary>
        /// <param name="_X">World position, within 16 m of the camera.</param>
        /// <returns>-1 to 1 and a little more; 0 is upright.</returns>
        public float BendAt(float _X) => this.bend[Mathf.FloorToInt(_X / CELL_SIZE) & (CELLS - 1)].x;

        /// <summary>
        /// Creates the texture.
        /// </summary>
        private void Awake()
        {
            this.texture = new Texture2D(CELLS, 1, TextureFormat.RGFloat, false, true) { name = "Plant Field", filterMode = FilterMode.Point };
            this.Upload();
        }

        /// <summary>
        /// Destroys the texture.
        /// </summary>
        private void OnDestroy() => Destroy(this.texture);

        /// <summary>
        /// Simulates the frame after the characters have moved.
        /// </summary>
        private void LateUpdate() => this.Step(this.cameraTransform.position.x, Time.deltaTime);

        /// <summary>
        /// Simulates one frame.
        /// </summary>
        /// <param name="_CameraX">World position of the camera.</param>
        /// <param name="_DeltaTime">Length of the frame in seconds; 0 in a pause, which keeps the swing.</param>
        internal void Step(float _CameraX, float _DeltaTime)
        {
            if (_DeltaTime <= 0)
            {
                return; // pause: keep the swing
            }

            var _changed = this.MoveWindow(Mathf.FloorToInt(_CameraX / CELL_SIZE) - CELLS / 2);
            var _touched = this.FindTargets();

            if (this.Resting && !_touched && !_changed)
            {
                return;
            }

            this.Resting = !_touched;

            for (var _left = Mathf.Min(_DeltaTime, 0.1f); _left > 0; _left -= LONGEST_STEP)
            {
                this.Swing(Mathf.Min(_left, LONGEST_STEP));
            }

            if (this.Resting)
            {
                for (var _i = 0; _i < CELLS; _i++)
                {
                    this.bend[_i].x = 0;
                    this.speed[_i] = 0;
                }
            }

            this.Upload();
        }

        /// <summary>
        /// Moves the window. <br/>
        /// <i>A place always has the same cell, so the field never scrolls. What comes in at one end starts at rest.</i>
        /// </summary>
        /// <param name="_FirstCell">The new first cell.</param>
        /// <returns>True if it has moved.</returns>
        private bool MoveWindow(int _FirstCell)
        {
            if (_FirstCell == this.firstCell)
            {
                return false;
            }

            var _moved = (long)_FirstCell - this.firstCell;
            var _fresh = (int)Math.Min(Math.Abs(_moved), CELLS);
            var _from = _moved > 0 ? _FirstCell + CELLS - _fresh : _FirstCell;

            for (var _cell = _from; _cell < _from + _fresh; _cell++)
            {
                var _i = _cell & (CELLS - 1); // also right for negative places
                this.bend[_i] = default;
                this.speed[_i] = 0;
                this.side[_i] = 0;
            }

            this.firstCell = _FirstCell;
            return true;
        }

        /// <summary>
        /// Finds out how far the characters push each cell.
        /// </summary>
        /// <returns>True if anybody touches a cell.</returns>
        private bool FindTargets()
        {
            Array.Clear(this.target, 0, CELLS);

            for (var _i = this.walkers.Count - 1; _i >= 0; _i--)
            {
                var _walker = this.walkers[_i];

                if (_walker.Transform == null)
                {
                    this.walkers.RemoveAt(_i);
                    continue;
                }

                if (!_walker.Transform.gameObject.activeInHierarchy)
                {
                    continue; // back in its pool
                }

                var _feet = _walker.Transform.position;
                var _from = Math.Max(Mathf.FloorToInt((_feet.x - _walker.Radius) / CELL_SIZE), this.firstCell);
                var _to = Math.Min(Mathf.FloorToInt((_feet.x + _walker.Radius) / CELL_SIZE), this.firstCell + CELLS - 1);

                for (var _cell = _from; _cell <= _to; _cell++)
                {
                    var _distance = (_cell + 0.5f) * CELL_SIZE - _feet.x;
                    var _push = 1 - Mathf.Abs(_distance) / _walker.Radius;
                    var _c = _cell & (CELLS - 1);

                    if (_push <= Mathf.Abs(this.target[_c]))
                    {
                        continue;
                    }

                    if (this.side[_c] == 0)
                    {
                        this.side[_c] = (sbyte)(_distance < 0 ? -1 : 1); // stays until everybody has left: no flip while somebody walks past
                    }

                    this.target[_c] = this.side[_c] * _push;
                    this.bend[_c].y = _feet.y;
                }
            }

            var _touched = false;

            for (var _i = 0; _i < CELLS; _i++)
            {
                if (this.target[_i] == 0)
                {
                    this.side[_i] = 0;
                }
                else
                {
                    _touched = true;
                }
            }

            return _touched;
        }

        /// <summary>
        /// Moves all cells toward their targets.
        /// </summary>
        /// <param name="_DeltaTime">Length of the step in seconds.</param>
        private void Swing(float _DeltaTime)
        {
            for (var _i = 0; _i < CELLS; _i++)
            {
                var _held = this.side[_i] != 0;
                Spring(ref this.bend[_i].x, ref this.speed[_i], this.target[_i], _held ? HELD_STIFFNESS : FREE_STIFFNESS, _held ? HELD_DAMPING : FREE_DAMPING, _DeltaTime);

                if (Mathf.Abs(this.bend[_i].x) > 0.002f || Mathf.Abs(this.speed[_i]) > 0.02f)
                {
                    this.Resting = false;
                }
            }
        }

        /// <summary>
        /// Moves a value like a damped spring. <br/>
        /// <i>The damping is solved for the end of the step: a long step cannot turn the speed around and blow up.</i>
        /// </summary>
        /// <param name="_Value">The value.</param>
        /// <param name="_Speed">Its speed.</param>
        /// <param name="_Target">Where it comes to rest.</param>
        /// <param name="_Stiffness">Strength of the spring.</param>
        /// <param name="_Damping">1 stops without swinging, less swings.</param>
        /// <param name="_DeltaTime">Length of the step in seconds.</param>
        internal static void Spring(ref float _Value, ref float _Speed, float _Target, float _Stiffness, float _Damping, float _DeltaTime)
        {
            _Speed = (_Speed + (_Target - _Value) * _Stiffness * _DeltaTime) / (1 + 2 * _Damping * Mathf.Sqrt(_Stiffness) * _DeltaTime);
            _Value += _Speed * _DeltaTime;
        }

        /// <summary>
        /// Hands the bend to the shader.
        /// </summary>
        private void Upload()
        {
            this.texture.GetPixelData<Vector2>(0).CopyFrom(this.bend); // SetPixelData with an array makes garbage
            this.texture.Apply(false);
            Shader.SetGlobalTexture(fieldId, this.texture);
        }
        #endregion
    }
}
