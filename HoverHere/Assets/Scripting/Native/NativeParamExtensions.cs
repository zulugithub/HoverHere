// ############################################################################
// Free RC helicopter Simulator
// Unity conversions of the parameter struct values (ModelParams.g.cs is Unity free and holds doubles). Global namespace on purpose: the
// extension methods are used by Helicopter_Main, Helicopter_Rotor and the parameter UI without extra usings.
// The values stay in the right handed physics convention (no handedness conversion here, see Helper.ConvertRightHandedToLeftHanded*).
// ############################################################################

using UnityEngine;

public static class NativeParamExtensions
{
    public static Vector3 ToVector3(this HoverHere.Native.Vec3d v)
    {
        return new Vector3((float)v.x, (float)v.y, (float)v.z);
    }
}

/// <summary>The geometry of a rotor as the visualization and audio code needs it (the Mainrotor / Rotor structs of ModelParams are different types).</summary>
public readonly struct NativeRotorGeometry
{
    public readonly int b;                         // number of blades
    public readonly HoverHere.Native.Vec3d posLH;  // [m] position relative to the center of gravity (right handed)
    public readonly HoverHere.Native.Vec3d oriLH;  // [deg] orientation (right handed, S123)
    public readonly HoverHere.Native.Vec3d dirLH;  // [-] shaft direction

    private NativeRotorGeometry(int b, HoverHere.Native.Vec3d posLH, HoverHere.Native.Vec3d oriLH, HoverHere.Native.Vec3d dirLH)
    {
        this.b = b;
        this.posLH = posLH;
        this.oriLH = oriLH;
        this.dirLH = dirLH;
    }

    public static NativeRotorGeometry From(in HoverHere.Native.ParamGroups.Mainrotor r)
    {
        return new NativeRotorGeometry(r.b, r.posLH, r.oriLH, r.dirLH);
    }

    public static NativeRotorGeometry From(in HoverHere.Native.ParamGroups.Rotor r)
    {
        return new NativeRotorGeometry(r.b, r.posLH, r.oriLH, r.dirLH);
    }
}
