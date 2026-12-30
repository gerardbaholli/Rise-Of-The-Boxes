using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace RiseOfTheBoxes.Monolith
{
    /// <summary>Shapes drawn by the Mark shader. The numbers are part of its vertex layout.</summary>
    public enum MarkShape
    {
        Ring = 0,
        OpenCorners = 1,
        ClosedFrame = 2,
        Dust = 3,
        EnergyRing = 4,
        Mote = 5,
        Line = 6
    }

    /// <summary>One flat mark in the world. The colour is linear and may be brighter than 1.</summary>
    public struct Mark
    {
        public Vector3 Centre;
        public float Azimuth;
        public bool IsUpright;
        public float Size;
        public MarkShape Shape;
        public float Parameter;
        public Color Colour;
        public float Opacity;
    }

    /// <summary>A mark that lives for a moment: size and opacity follow its age.</summary>
    public struct TimedMark
    {
        public Mark Mark;
        public float Age;
        public float Duration;
        public float StartSize;
        public float EndSize;
        public float Rise;
    }

    /// <summary>
    /// Draws every mark of the game (aim, rings, dust, motes) with one dynamic mesh, one material and one draw call.
    /// Marks are painted in the order they are added: first the aim, then the effects, then the motes. Nothing is allocated per frame.
    /// </summary>
    [DefaultExecutionOrder(95)]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    [DisallowMultipleComponent]
    public sealed class MarkBatch : MonoBehaviour
    {
        private const int Capacity = 260;
        private const int MotesPerDanger = 22;
        private const int MaxMotes = 2 * MotesPerDanger;
        private const float MoteCeiling = 14.5f;
        private const float MoteFloor = -2f;
        private const float FaintestOpacity = 0.003f;

        private const MeshUpdateFlags Flags = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices |
                                              MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        // Same layout as tools/mark_vertex_layout.md and MonolithMark.shader: 44 bytes.
        [StructLayout(LayoutKind.Sequential)]
        private struct MarkVertex
        {
            public Vector3 Position;
            public Color Colour;
            public Vector4 Shape;
        }

        private struct Mote
        {
            public float Side;
            public float Distance;
            public float Depth;
            public float Height;
            public float Speed;
            public float Size;
            public float Phase;
        }

        [Tooltip("Scintille che salgono ai lati della torre quando è quasi piena.")]
        [SerializeField] private bool showMotes = true;

        private readonly MarkVertex[] vertices = new MarkVertex[Capacity * 4];
        private readonly TimedMark[] timed = new TimedMark[Capacity];
        private readonly Mote[] motes = new Mote[MaxMotes];

        private int count;
        private int timedCount;
        private int moteCount;
        private Mesh mesh;
        private MeshRenderer meshRenderer;

        public static MarkBatch Active { get; private set; }

        private void Awake()
        {
            meshRenderer = GetComponent<MeshRenderer>();
            CreateMesh();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            meshRenderer.enabled = false;
        }

        private void OnEnable() => Active = this;

        private void OnDisable()
        {
            if (Active == this)
                Active = null;
        }

        private void OnDestroy() => Destroy(mesh);

        /// <summary>Draws a mark for this frame only.</summary>
        public void Add(in Mark mark)
        {
            if (count >= Capacity || mark.Opacity < FaintestOpacity || mark.Size <= 0f)
                return;

            float azimuth = mark.Azimuth * Mathf.Deg2Rad;
            float cos = Mathf.Cos(azimuth);
            float sin = Mathf.Sin(azimuth);

            // The thin line covers a small part of its quad: the empty sides are not drawn.
            float side = mark.Shape == MarkShape.Line ? Mathf.Min(1f, 1.6f * mark.Parameter + 0.05f) : 1f;

            Vector3 across = new Vector3(-sin, 0f, cos) * (mark.Size * side);
            Vector3 along = (mark.IsUpright ? Vector3.up : new Vector3(-cos, 0f, -sin)) * mark.Size;

            Color colour = mark.Colour;
            colour.a = mark.Opacity;

            int first = count * 4;
            Write(first, mark.Centre - across - along, colour, new Vector4(-side, -1f, (float)mark.Shape, mark.Parameter));
            Write(first + 1, mark.Centre + across - along, colour, new Vector4(side, -1f, (float)mark.Shape, mark.Parameter));
            Write(first + 2, mark.Centre + across + along, colour, new Vector4(side, 1f, (float)mark.Shape, mark.Parameter));
            Write(first + 3, mark.Centre - across + along, colour, new Vector4(-side, 1f, (float)mark.Shape, mark.Parameter));
            count++;
        }

        /// <summary>Starts a mark that grows and fades by itself.</summary>
        public void Play(in TimedMark mark)
        {
            if (timedCount < Capacity)
                timed[timedCount++] = mark;
        }

        private void LateUpdate()
        {
            float deltaTime = MonolithMath.DeltaTime;
            DrawTimedMarks(deltaTime);
            DrawMotes(deltaTime);
            Upload();
            count = 0;
        }

        private void DrawTimedMarks(float deltaTime)
        {
            int kept = 0;

            for (int i = 0; i < timedCount; i++)
            {
                TimedMark current = timed[i];
                current.Age += deltaTime;

                if (current.Age >= current.Duration)
                    continue;

                timed[kept++] = current;

                if (current.Age < 0f)
                    continue;

                float t = current.Age / current.Duration;
                float eased = MonolithMath.OutCubic(t);
                Mark mark = current.Mark;
                mark.Size = Mathf.Lerp(current.StartSize, current.EndSize, eased);
                mark.Centre.y += current.Rise * eased;

                switch (mark.Shape)
                {
                    case MarkShape.EnergyRing:
                        // The shader opens it, thins it and fades it from its progress.
                        mark.Parameter = t;
                        break;
                    case MarkShape.Dust:
                        mark.Opacity *= (1f - t) * Mathf.Min(1f, t * 8f);
                        break;
                    default:
                        mark.Opacity *= 1f - t;
                        break;
                }

                Add(mark);
            }

            timedCount = kept;
        }

        /// <summary>They rise beside the tower, never in front of the grid: their place is chosen in the space of the camera.</summary>
        private void DrawMotes(float deltaTime)
        {
            MonolithDirector director = MonolithDirector.Active;

            if (director == null || director.Palette == null)
                return;

            float danger = director.IsOver ? 0f : director.Danger;
            int wanted = showMotes ? Mathf.Min(MaxMotes, Mathf.RoundToInt(danger * MotesPerDanger)) : 0;

            while (moteCount < wanted)
            {
                motes[moteCount++] = new Mote
                {
                    Side = EffectRandom.Value < 0.5f ? -1f : 1f,
                    Distance = 5.7f + EffectRandom.Value * 4.5f,
                    Depth = (EffectRandom.Value - 0.5f) * 7f,
                    Height = -1.5f - EffectRandom.Value * 6f,
                    Speed = 0.7f + EffectRandom.Value * 1.1f,
                    Size = 0.045f + EffectRandom.Value * 0.06f,
                    Phase = EffectRandom.Value * 2f * Mathf.PI
                };
            }

            Color colour = Color.Lerp(director.Palette.warnings[1].ToLinear(), director.Palette.warnings[2].ToLinear(), danger - 1f);
            Vector3 outwards = MonolithMath.Outwards(director.ViewAzimuth);

            for (int i = 0; i < moteCount; i++)
            {
                motes[i].Height += motes[i].Speed * deltaTime * (0.8f + danger * 0.5f);

                if (motes[i].Height >= MoteCeiling)
                {
                    if (moteCount > wanted)
                    {
                        motes[i] = motes[--moteCount];
                        i--;
                        continue;
                    }

                    motes[i].Height = MoteFloor;
                }

                Mote mote = motes[i];
                // Two calls on purpose: Mathf.Min with three values allocates an array.
                float fade = Mathf.Min(1f, Mathf.Min((mote.Height - MoteFloor) / 2.5f, (MoteCeiling - mote.Height) / 4f));

                if (fade <= 0f)
                    continue;

                float across = mote.Side * mote.Distance + Mathf.Sin(mote.Height * 0.8f + mote.Phase) * 0.25f;

                Add(new Mark
                {
                    Centre = outwards * mote.Depth + director.ViewRight * across + Vector3.up * mote.Height,
                    Azimuth = director.ViewAzimuth,
                    IsUpright = true,
                    Size = mote.Size,
                    Shape = MarkShape.Mote,
                    Colour = colour,
                    Opacity = 0.75f * fade
                });
            }
        }

        private void Upload()
        {
            bool isVisible = count > 0;

            if (meshRenderer.enabled != isVisible)
                meshRenderer.enabled = isVisible;

            if (!isVisible)
                return;

            mesh.SetVertexBufferData(vertices, 0, 0, count * 4, 0, Flags);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, count * 6), Flags);
        }

        private void Write(int index, Vector3 position, Color colour, Vector4 shape)
        {
            vertices[index].Position = position;
            vertices[index].Colour = colour;
            vertices[index].Shape = shape;
        }

        private void CreateMesh()
        {
            mesh = new Mesh { name = "Marks", hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();

            mesh.SetVertexBufferParams(Capacity * 4,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4));

            ushort[] indices = new ushort[Capacity * 6];

            for (int i = 0; i < Capacity; i++)
            {
                int vertex = i * 4;
                int index = i * 6;
                indices[index] = (ushort)vertex;
                indices[index + 1] = (ushort)(vertex + 1);
                indices[index + 2] = (ushort)(vertex + 2);
                indices[index + 3] = (ushort)vertex;
                indices[index + 4] = (ushort)(vertex + 2);
                indices[index + 5] = (ushort)(vertex + 3);
            }

            mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
            mesh.SetIndexBufferData(indices, 0, 0, indices.Length, Flags);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, 0), Flags);

            // Every mark stays around the tower: the bounds never change.
            mesh.bounds = new Bounds(new Vector3(0f, 6f, 0f), new Vector3(30f, 44f, 30f));
        }
    }
}
