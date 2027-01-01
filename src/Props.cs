using System.Numerics;
using Raylib_cs;
namespace Blurred;

public enum PropKind : byte { Boost, Barrier, Pylon, Crystal, Rock, Pine, Tower, Lamp, Arch, Sign }
public struct Prop { public PropKind Kind; public Vector2 Pos; public float Yaw, Scale; }

/// <summary>Everything that can be placed with the map maker: what it looks like and where it is solid.</summary>
public static class Props
{
    public const int Count = 10;
    public static readonly string[] Names = ["Boost pad", "Barrier", "Pylon", "Crystal", "Rock", "Pine", "Tower", "Lamp", "Arch", "Sign"];
    /// <summary>Solid circles in the prop's own space (x forward, y to the right).</summary>
    public static (Vector2 at, float r)[] Solid(PropKind k) => k switch
    {
        PropKind.Barrier => [(new(0, -1.7f), 0.6f), (new(0, -0.57f), 0.6f), (new(0, 0.57f), 0.6f), (new(0, 1.7f), 0.6f)], PropKind.Pylon => [(default, 0.5f)], PropKind.Crystal => [(default, 1.2f)], PropKind.Rock => [(default, 1.6f)], PropKind.Pine => [(default, 0.5f)],
        PropKind.Tower => [(default, 4.4f)], PropKind.Lamp => [(default, 0.3f)], PropKind.Arch => [(new(0, -11), 0.7f), (new(0, 11), 0.7f)], PropKind.Sign => [(new(0, -1.9f), 0.3f), (new(0, 0), 0.3f), (new(0, 1.9f), 0.3f)], _ => []
    };
    static Color Glow(int r, int g, int b) => new(r, g, b, 150); static Color Plain(int r, int g, int b) => new(r, g, b, 255); static Color Matte(int r, int g, int b) => new(r, g, b, 210);
    internal static void Build(PropKind k, Render.Builder b)
    {
        Vector3 X = Vector3.UnitX; var ice = Glow(104, 208, 255);
        switch (k)
        {
            case PropKind.Boost:
                var gold = new Color(255, 196, 40, 150); b.Box(new(0, 0.02f, 0), X, new(4.2f, 0.08f, 3.6f), Plain(34, 38, 52)); foreach (int s in new[] { -1, 1 }) b.Box(new(0, 0.05f, s * 1.72f), X, new(4.2f, 0.1f, 0.14f), gold);
                for (int i = 0; i < 3; i++) foreach (int s in new[] { -1, 1 }) { float x = -1.35f + i * 1.25f; Vector3 V(float a, float z) => new(x + a, 0.085f, z * s); var (p, q, r, t) = (V(0.55f, 0), V(0, 0), V(-0.85f, 1.3f), V(-0.3f, 1.3f)); if (s > 0) b.Quad(p, q, r, t, gold); else b.Quad(t, r, q, p, gold); } break;
            case PropKind.Barrier: b.Bevel(new(0, 0.55f, 0), new(0.95f, 1.15f, 4.5f), 0.16f, Matte(226, 231, 240)); foreach (int s in new[] { -1, 1 }) b.Box(new(s * 0.48f, 0.72f, 0), X, new(0.05f, 0.2f, 3.9f), Glow(255, 122, 84)); break;
            case PropKind.Pylon: b.Bevel(new(0, 0.07f, 0), new(1, 0.14f, 1), 0.04f, Plain(44, 46, 58)); b.Lathe(default, [new(0.36f, 0.14f), new(0.25f, 0.55f)], 16, Plain(255, 118, 52)); b.Lathe(default, [new(0.25f, 0.55f), new(0.18f, 0.82f)], 16, Plain(244, 246, 250)); b.Lathe(default, [new(0.18f, 0.82f), new(0.09f, 1.2f), new(0, 1.22f)], 16, Plain(255, 118, 52)); break;
            case PropKind.Crystal:
                var g = new Random(3); for (int i = 0; i < 7; i++) { float a = i * 2.4f, l = i == 0 ? 4.4f : 1.6f + g.NextSingle() * 1.5f, t = i == 0 ? 0.08f : 0.5f; Render.Gem(b, new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * (i == 0 ? 0 : 0.6f) - new Vector3(0, 0.2f, 0), new(MathF.Cos(a) * t, 1, MathF.Sin(a) * t), l, i == 0 ? 0.62f : 0.36f); } break;
            case PropKind.Rock: Render.Rock(b, new(0, -0.5f, 0), 1.75f, 2.7f, 5, 3, 30, 14, new Color(255, 255, 255, 212)); break;
            case PropKind.Pine: Render.Fir(b); break;
            case PropKind.Tower: b.Block(default, 8, 16, new Color(208, 216, 230, 220)); b.Box(new(0, 13.6f, 0), X, new(8.06f, 0.3f, 8.06f - 1.6f), ice); b.Box(new(0, 13.6f, 0), X, new(8.06f - 1.6f, 0.3f, 8.06f), ice); break;
            case PropKind.Lamp: b.Lathe(default, [new(0.28f, 0), new(0.28f, 0.3f), new(0.1f, 0.4f), new(0.08f, 6.2f)], 10, Plain(52, 56, 70)); b.Box(new(0.9f, 6.15f, 0), X, new(2, 0.14f, 0.2f), Plain(52, 56, 70)); b.Box(new(1.4f, 6.04f, 0), X, new(1.1f, 0.1f, 0.34f), Glow(255, 226, 170)); break;
            case PropKind.Arch: foreach (int s in new[] { -1, 1 }) b.Bevel(new(0, 3.6f, s * 11), new(1.1f, 8, 1.1f), 0.16f, Plain(52, 58, 78)); b.Bevel(new(0, 7.8f, 0), new(1.3f, 1.3f, 24), 0.2f, Plain(232, 237, 246)); foreach (int s in new[] { -1, 1 }) b.Box(new(s * 0.66f, 7.8f, 0), X, new(0.05f, 0.24f, 21), ice); break;
            default: foreach (int s in new[] { -1, 1 }) b.Box(new(0.1f, 1, s * 1.7f), X, new(0.18f, 2.2f, 0.18f), Plain(52, 56, 70)); b.Bevel(new(0, 2.3f, 0), new(0.22f, 1.7f, 4.8f), 0.07f, Plain(34, 38, 52));
                for (int i = 0; i < 3; i++) foreach (int s in new[] { -1, 1 }) { float z = -1.5f + i * 1.3f; Vector3 V(float y, float a) => new(-0.125f, 2.3f + y * s, z + a); b.Tri2(V(0, 0.7f), V(0.6f, 0), V(0.6f, 0.38f), V(0, 1.08f), Glow(255, 122, 84)); } break;
        }
    }
}
