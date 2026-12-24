using System;
using System.Linq;

namespace Diorama;

public static class StagePositions
{
    public static float GetX(StagePosition position) => ((int)position + 1) / 6f;

    public static StagePosition FindNearest(float x)
    {
        return Enum.GetValues<StagePosition>().MinBy(position => Math.Abs(GetX(position) - x));
    }

    public static StagePosition? Parse(string name) => name switch
    {
        "left" => StagePosition.Left,
        "midleft" => StagePosition.MidLeft,
        "center" => StagePosition.Center,
        "midright" => StagePosition.MidRight,
        "right" => StagePosition.Right,
        _ => null
    };
}
