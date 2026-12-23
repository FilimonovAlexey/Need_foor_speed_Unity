using System.Collections.Generic;
using UnityEngine;

namespace Game.Track
{
    /// <summary>
    /// Осевая линия трассы: точки, расстояния и кривизна. Используется для прогресса, позиций и ИИ.
    /// </summary>
    public class TrackPath : MonoBehaviour
    {
        [SerializeField] private Vector3[] points = new Vector3[0];
        [SerializeField] private float[] distances = new float[0];
        [SerializeField] private float[] curvatures = new float[0];
        [SerializeField] private float trackWidth = 14f;

        public IReadOnlyList<Vector3> Points => points;
        public int Count => points.Length;
        public float TrackWidth => trackWidth;
        private float _totalLength;
        private float _segmentLength;

        public float TotalLength
        {
            get
            {
                EnsureCache();
                return _totalLength;
            }
        }

        public float SegmentLength
        {
            get
            {
                EnsureCache();
                return _segmentLength;
            }
        }

        private void Awake()
        {
            RebuildCache();
        }

        // Кэш строится при первом обращении, чтобы длина была доступна и в редакторе, и в игре.
        private void EnsureCache()
        {
            if (_totalLength <= 0f && points.Length > 0) RebuildCache();
        }

        public void SetPoints(Vector3[] value, float width)
        {
            points = value;
            trackWidth = width;
            RebuildCache();
        }

        private void RebuildCache()
        {
            int n = points.Length;
            distances = new float[n];
            curvatures = new float[n];
            _totalLength = 0f;
            _segmentLength = 0f;
            if (n == 0) return;

            float total = 0f;
            for (int i = 0; i < n; i++)
            {
                distances[i] = total;
                total += Vector3.Distance(points[i], points[(i + 1) % n]);
            }
            _totalLength = total;
            _segmentLength = total / n;

            int span = Mathf.Max(2, Mathf.RoundToInt(8f / Mathf.Max(0.01f, SegmentLength)));
            for (int i = 0; i < n; i++)
            {
                Vector3 t0 = GetTangent(i - span);
                Vector3 t1 = GetTangent(i + span);
                float angle = Vector3.SignedAngle(t0, t1, Vector3.up) * Mathf.Deg2Rad;
                curvatures[i] = angle / Mathf.Max(0.01f, 2f * span * SegmentLength);
            }
        }

        public int Wrap(int index)
        {
            int n = points.Length;
            if (n == 0) return 0;
            return ((index % n) + n) % n;
        }

        public Vector3 GetPoint(int index) => points[Wrap(index)];

        public float GetDistance(int index) => distances[Wrap(index)];

        public float GetCurvature(int index) => curvatures.Length == 0 ? 0f : curvatures[Wrap(index)];

        public Vector3 GetTangent(int index)
        {
            if (points.Length == 0) return Vector3.forward;
            Vector3 direction = GetPoint(index + 1) - GetPoint(index - 1);
            direction.y = 0f;
            return direction.sqrMagnitude > 1e-8f ? direction.normalized : Vector3.forward;
        }

        public Vector3 GetRight(int index)
        {
            Vector3 right = Vector3.Cross(Vector3.up, GetTangent(index));
            return right.sqrMagnitude > 1e-8f ? right.normalized : Vector3.right;
        }

        public int GetClosestIndex(Vector3 position, int hint, int window = 40)
        {
            int n = points.Length;
            if (n == 0) return 0;

            int best = 0;
            float bestDistance = float.MaxValue;

            if (hint < 0)
            {
                for (int i = 0; i < n; i++)
                {
                    Vector3 d = points[i] - position;
                    d.y = 0f;
                    float sq = d.sqrMagnitude;
                    if (sq < bestDistance)
                    {
                        bestDistance = sq;
                        best = i;
                    }
                }
                return best;
            }

            // Перебираем от подсказки наружу: при равных расстояниях побеждает ближайший по индексу,
            // поэтому у стартовой линии прогресс не «перескакивает» между концом и началом круга.
            best = Wrap(hint);
            bestDistance = float.MaxValue;
            for (int step = 0; step <= window; step++)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    if (step == 0 && sign == 1) continue;
                    int i = Wrap(hint + step * sign);
                    Vector3 d = points[i] - position;
                    d.y = 0f;
                    float sq = d.sqrMagnitude;
                    if (sq < bestDistance)
                    {
                        bestDistance = sq;
                        best = i;
                    }
                }
            }
            return best;
        }

        /// <summary>
        /// Расстояние вдоль трассы от стартовой линии до точки position (в метрах).
        /// </summary>
        public float GetProgress(Vector3 position, ref int hint)
        {
            if (points.Length == 0) return 0f;
            hint = GetClosestIndex(position, hint);
            Vector3 delta = position - points[hint];
            delta.y = 0f;
            float along = Mathf.Clamp(Vector3.Dot(delta, GetTangent(hint)), -SegmentLength, SegmentLength);
            // У стартовой линии ближайшей может оказаться первая точка, а точка — чуть позади неё.
            // Это конец круга, а не начало следующего.
            if (hint == 0 && along < 0f) return TotalLength + along;
            return distances[hint] + along;
        }

        public int GetIndexAtDistance(float distance)
        {
            if (distances.Length == 0) return 0;
            float d = Mathf.Repeat(distance, TotalLength);
            int lo = 0;
            int hi = distances.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (distances[mid] <= d) lo = mid;
                else hi = mid - 1;
            }
            return lo;
        }

        public Vector3 GetPointAtDistance(float distance)
        {
            if (points.Length == 0) return transform.position;
            float d = Mathf.Repeat(distance, TotalLength);
            int i = GetIndexAtDistance(d);
            int next = Wrap(i + 1);
            float segment = (i == points.Length - 1 ? TotalLength : distances[next]) - distances[i];
            float t = segment > 1e-4f ? Mathf.Clamp01((d - distances[i]) / segment) : 0f;
            return Vector3.Lerp(points[i], points[next], t);
        }

        public Vector3 GetTangentAtDistance(float distance) => GetTangent(GetIndexAtDistance(distance));
    }
}
