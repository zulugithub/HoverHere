// ############################################################################
// Free RC helicopter Simulator
// Typed access to single parameters of the generated struct ModelParams by their ParamMeta (byte offset + kind): the building block for
// generic parameter UIs, PlayerPrefs and the like. Component numbering follows the C++ library: scalars have one component, vec3 and bank
// parameters three (x, y, z / bank 1, 2, 3), a point list 3 * count (x, y, z of the points one after the other).
//
// Compiles without UnityEngine (C# 9, unsafe code as in the rest of the native layer).
// ############################################################################

using System;
using System.Collections.Generic;

namespace HoverHere.Native
{
    public static unsafe class ModelParamsAccess
    {
        // layout of ModelParams.g.cs Vec3ListN: int count, int reserved, then the items
        private const int ListHeader = 8;

        private static readonly Dictionary<string, ParamMeta> ByPath = BuildIndex();

        private static Dictionary<string, ParamMeta> BuildIndex()
        {
            Dictionary<string, ParamMeta> index = new Dictionary<string, ParamMeta>(ModelParamsMeta.Leaves.Length);
            foreach (ParamMeta meta in ModelParamsMeta.Leaves)
            {
                index.Add(meta.Path, meta);
            }
            return index;
        }

        /// <summary>The metadata of the parameter with this path (e.g. "helicopter/mainrotor/R"); throws KeyNotFoundException when there is none.</summary>
        public static ParamMeta Find(string path)
        {
            if (!ByPath.TryGetValue(path, out ParamMeta meta))
            {
                throw new KeyNotFoundException("no parameter '" + path + "' in the schema");
            }
            return meta;
        }

        /// <summary>Number of values stored: scalars 1, vec3 and bank 3, a point list 3 * its current point count.</summary>
        public static int ComponentCount(ref ModelParams parameters, ParamMeta meta)
        {
            switch (meta.Kind)
            {
                case ParamKind.Vec3:
                case ParamKind.Bank:
                    return 3;
                case ParamKind.PointList:
                    return 3 * GetPointCount(ref parameters, meta);
                case ParamKind.Mat3:
                    throw new NotSupportedException("matrix parameters are not part of ModelParams");
                default:
                    return 1;
            }
        }

        /// <summary>Value of one component as double (enum: option index, bool: 0 or 1).</summary>
        public static double Get(ref ModelParams parameters, ParamMeta meta, int component = 0)
        {
            CheckComponent(ref parameters, meta, component);
            fixed (ModelParams* root = &parameters)
            {
                byte* field = (byte*)root + meta.Offset;
                switch (meta.Kind)
                {
                    case ParamKind.Real:
                        return *(double*)field;
                    case ParamKind.Int:
                    case ParamKind.Enum:
                        return *(int*)field;
                    case ParamKind.Bool:
                        return *field != 0 ? 1.0 : 0.0;
                    case ParamKind.Vec3:
                    case ParamKind.Bank:
                        return ((double*)field)[component];
                    case ParamKind.PointList:
                        return *(double*)(field + ListHeader + 8 * component);
                    default:
                        throw new NotSupportedException("kind " + meta.Kind);
                }
            }
        }

        /// <summary>Stores one component (integers are rounded, bool is value != 0). The calculated parameters are not updated, see HoverHereParams.UpdateCalculated.</summary>
        public static void Set(ref ModelParams parameters, ParamMeta meta, int component, double value)
        {
            CheckComponent(ref parameters, meta, component);
            fixed (ModelParams* root = &parameters)
            {
                byte* field = (byte*)root + meta.Offset;
                switch (meta.Kind)
                {
                    case ParamKind.Real:
                        *(double*)field = value;
                        break;
                    case ParamKind.Int:
                    case ParamKind.Enum:
                        *(int*)field = (int)Math.Round(value, MidpointRounding.AwayFromZero);
                        break;
                    case ParamKind.Bool:
                        *field = (byte)(value != 0.0 ? 1 : 0);
                        break;
                    case ParamKind.Vec3:
                    case ParamKind.Bank:
                        ((double*)field)[component] = value;
                        break;
                    case ParamKind.PointList:
                        *(double*)(field + ListHeader + 8 * component) = value;
                        break;
                    default:
                        throw new NotSupportedException("kind " + meta.Kind);
                }
            }
        }

        public static double GetReal(ref ModelParams parameters, string path)
        {
            return Get(ref parameters, Find(path), 0);
        }

        public static void SetReal(ref ModelParams parameters, string path, double value)
        {
            Set(ref parameters, Find(path), 0, value);
        }

        /// <summary>Number of points of a point list parameter.</summary>
        public static int GetPointCount(ref ModelParams parameters, ParamMeta meta)
        {
            RequireList(meta);
            fixed (ModelParams* root = &parameters)
            {
                return Math.Max(0, Math.Min(*(int*)((byte*)root + meta.Offset), meta.Capacity));
            }
        }

        /// <summary>Resizes a point list (clamped to its capacity); new points keep what was stored there before. Returns the stored count.</summary>
        public static int SetPointCount(ref ModelParams parameters, ParamMeta meta, int count)
        {
            RequireList(meta);
            int stored = Math.Max(0, Math.Min(count, meta.Capacity));
            fixed (ModelParams* root = &parameters)
            {
                *(int*)((byte*)root + meta.Offset) = stored;
            }
            return stored;
        }

        private static void RequireList(ParamMeta meta)
        {
            if (meta.Kind != ParamKind.PointList)
            {
                throw new ArgumentException(meta.Path + " is not a point list");
            }
        }

        private static void CheckComponent(ref ModelParams parameters, ParamMeta meta, int component)
        {
            if (component < 0 || component >= ComponentCount(ref parameters, meta))
            {
                throw new ArgumentOutOfRangeException(nameof(component), meta.Path + ": component " + component + " of " + ComponentCount(ref parameters, meta));
            }
        }
    }
}
