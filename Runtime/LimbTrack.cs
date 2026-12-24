using System;
using System.Collections.Generic;
using UnityEngine;

namespace Unstrung
{
    /// <summary>One moment of a part's movement: how far it is from where the pose alone puts it.</summary>
    [Serializable]
    public struct LimbKey
    {
        public float time;
        public Vector3 move;
        public Quaternion turn;
        [Tooltip("Whatever the game wants to change at this key (the hand's fingers, say).")]
        public byte shape;

        public LimbKey(float time)
        {
            this.time = time;
            move = Vector3.zero;
            turn = Quaternion.identity;
            shape = 0;
        }
    }

    /// <summary>
    /// A part's keys in order of time, played smoothly from one to the next: it slows where the movement turns back and never
    /// swings past a key. For <see cref="LimbOverlay"/>. Looped, the last key runs on into the first.
    /// </summary>
    [Serializable]
    public sealed class LimbTrack
    {
        public List<LimbKey> keys = new List<LimbKey>();

        public bool IsEmpty => keys.Count == 0;

        /// <summary>The key at this time (within <paramref name="within"/> seconds), or -1.</summary>
        public int IndexAt(float time, float within = 0.001f)
        {
            for (int i = 0; i < keys.Count; i++)
                if (Mathf.Abs(keys[i].time - time) <= within) return i;
            return -1;
        }

        /// <summary>Puts a key in its place, over any already at its time.</summary>
        public void Set(LimbKey key)
        {
            int at = IndexAt(key.time);
            if (at >= 0)
            {
                keys[at] = key;
                return;
            }
            at = keys.Count;
            while (at > 0 && keys[at - 1].time > key.time) at--;
            keys.Insert(at, key);
        }

        /// <summary>The part at this time of something <paramref name="length"/> seconds long. At rest without keys.</summary>
        public LimbKey Sample(float time, float length, bool loop)
        {
            int n = keys.Count;
            if (n == 0) return new LimbKey(time);
            LimbKey result;
            int next = 0;
            while (next < n && keys[next].time <= time) next++;
            bool ends = next == 0 || next == n;
            if (n == 1 || (ends && !loop))
            {
                result = keys[Mathf.Clamp(next - 1, 0, n - 1)];
                result.time = time;
                return result;
            }

            LimbKey a = At(next - 1, length), b = At(next, length);
            float span = b.time - a.time;
            result = a;
            result.time = time;
            if (span <= 1e-5f) return result;
            LimbKey before = loop || next - 2 >= 0 ? At(next - 2, length) : a;
            LimbKey after = loop || next + 1 < n ? At(next + 1, length) : b;
            float t = Mathf.Clamp01((time - a.time) / span);
            float gapBefore = a.time - before.time, gapAfter = after.time - b.time;
            for (int i = 0; i < 3; i++)
                result.move[i] = Curve(before.move[i], a.move[i], b.move[i], after.move[i], gapBefore, span, gapAfter, t);
            Quaternion q0 = Near(before.turn, a.turn), q2 = Near(b.turn, a.turn), q3 = Near(after.turn, q2);
            var turn = new Quaternion();
            for (int i = 0; i < 4; i++)
                turn[i] = Curve(q0[i], a.turn[i], q2[i], q3[i], gapBefore, span, gapAfter, t);
            result.turn = turn.normalized;
            return result;
        }

        // A key by its place, going round into the time before and after for a loop.
        LimbKey At(int index, float length)
        {
            int n = keys.Count;
            int round = Mathf.FloorToInt((float)index / n);
            LimbKey key = keys[index - round * n];
            key.time += round * length;
            return key;
        }

        static Quaternion Near(Quaternion q, Quaternion to) =>
            Quaternion.Dot(q, to) < 0f ? new Quaternion(-q.x, -q.y, -q.z, -q.w) : q;

        // A cubic from b to c that stays between them.
        static float Curve(float a, float b, float c, float d, float gapBefore, float span, float gapAfter, float t)
        {
            float slope = (c - b) / span;
            float m0 = Tangent(gapBefore > 1e-5f ? (b - a) / gapBefore : 0f, slope) * span;
            float m1 = Tangent(slope, gapAfter > 1e-5f ? (d - c) / gapAfter : 0f) * span;
            float t2 = t * t, t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * b + (t3 - 2f * t2 + t) * m0 + (3f * t2 - 2f * t3) * c + (t3 - t2) * m1;
        }

        static float Tangent(float before, float after) => before * after <= 0f ? 0f : 2f * before * after / (before + after);
    }
}
