using System.Collections.Generic;
using System.IO;
using System.Xml;
using System.Xml.Serialization;
using HoverHere.Native;

namespace HoverHere.HelicopterPack
{
    // ##################################################################################
    // Manifest <id>_pack.xml of a helicopter pack, written by the Blender exporter (HELICOPTER_PACK_SPEC.md, chapter 6).
    // Pure data: which glTF nodes are what, setups, animation channels, anchors and lights.
    // ##################################################################################
    [XmlRoot("stru_helicopter_pack")]
    public class HelicopterPackManifest
    {
        public const int supported_format_version = 1;

        [XmlAttribute("format_version")] public int format_version;

        public string id;
        public string name;
        public string author;
        public string version;
        public string date;
        public string info;
        public string homepagelink; // optional, "Open link" button of the helicopter selection
        public string downloadlink; // optional
        public string license;
        public string generator;
        public string source;
        public float scale = 1.0f;
        public int parameter_schema_version;
        public string model;
        public string preview;

        [XmlArray("parameter_files"), XmlArrayItem("file")]
        public List<PackParameterFile> parameter_files = new List<PackParameterFile>();

        public string geometry_parameter;

        [XmlArray("groups"), XmlArrayItem("group")]
        public List<PackGroup> groups = new List<PackGroup>();

        [XmlArray("canopy_materials"), XmlArrayItem("material")]
        public List<PackCanopyMaterial> canopy_materials = new List<PackCanopyMaterial>();

        [XmlArray("setups"), XmlArrayItem("setup")]
        public List<PackSetup> setups = new List<PackSetup>();

        [XmlArray("channels"), XmlArrayItem("channel")]
        public List<PackChannel> channels = new List<PackChannel>();

        [XmlArray("anchors"), XmlArrayItem("anchor")]
        public List<PackAnchor> anchors = new List<PackAnchor>();

        [XmlArray("lights"), XmlArrayItem("light")]
        public List<PackLight> lights = new List<PackLight>();



        // ##################################################################################
        // read and check a manifest file
        // ##################################################################################
        public static HelicopterPackManifest Load(string path)
        {
            HelicopterPackManifest manifest;
            using (FileStream stream = File.OpenRead(path))
            {
                manifest = (HelicopterPackManifest)new XmlSerializer(typeof(HelicopterPackManifest)).Deserialize(stream);
            }

            if (manifest.format_version != supported_format_version)
                throw new InvalidDataException(path + ": format_version " + manifest.format_version + " is not supported (expected " + supported_format_version + "), please update HoverHere");
            if (string.IsNullOrEmpty(manifest.id) || string.IsNullOrEmpty(manifest.model))
                throw new InvalidDataException(path + ": <id> or <model> is missing");
            if (manifest.scale <= 0.0f)
                throw new InvalidDataException(path + ": <scale> must be positive");
            // parameter files of a newer schema (renamed or moved parameters) cannot be read; older ones would need a migration (chapter 7),
            // but schema_version 1 is the first one
            if (manifest.parameter_schema_version > ModelParamsMeta.SchemaVersion)
                throw new InvalidDataException(path + ": parameter_schema_version " + manifest.parameter_schema_version + " is newer than the parameter schema of this HoverHere (" + ModelParamsMeta.SchemaVersion + "), please update HoverHere");
            return manifest;
        }

        public PackGroup Group(string role)
        {
            return groups.Find(g => g.role == role);
        }

        public PackChannel Channel(string channel_id)
        {
            return channels.Find(c => c.id == channel_id);
        }

        /// <summary>
        /// Channels shown in a setup (null: a pack without setups shows its general channels). A setup-specific channel replaces the general
        /// channel of the same role (chapter 5.4); mirrored channels follow the same rule.
        /// </summary>
        public List<PackChannel> Active_Channels(PackSetup setup)
        {
            var listed = new List<PackChannel>();
            if (setup == null)
                listed.AddRange(channels.FindAll(c => c.Is_General));
            else
            {
                foreach (string channel_id in setup.channels)
                {
                    PackChannel channel = Channel(channel_id);
                    if (channel != null && !listed.Contains(channel))
                        listed.Add(channel);
                }
            }
            return listed.FindAll(c => !(c.Is_General && listed.Exists(other => other.role == c.role && !other.Is_General)));
        }

        public string Default_Parameter_File()
        {
            PackParameterFile file = parameter_files.Find(f => f.is_default);
            return file != null ? file.file : (parameter_files.Count > 0 ? parameter_files[0].file : null);
        }
    }
    // ##################################################################################



    public class PackParameterFile
    {
        [XmlAttribute("default")] public bool is_default;
        [XmlText] public string file;
    }

    /// <summary>
    /// Always visible group (fuselage, rotors, mechanics, ...); roots are the top glTF nodes of the group, origin its reference empty.
    /// A blur group lists the objects shown at low rpm and replaced by the blur at speed (low_rpm, tag collection &lt;ROTOR&gt;_LOW_RPM_EXPORT).
    /// </summary>
    public class PackGroup
    {
        [XmlAttribute] public string role;
        [XmlAttribute] public string collection;
        [XmlAttribute] public string origin;
        [XmlAttribute] public string mechanics;
        [XmlElement("root")] public List<string> roots = new List<string>();
        [XmlElement("fixed")] public List<string> fixed_parts = new List<string>();
        [XmlElement("rotating")] public List<string> rotating_parts = new List<string>();
        [XmlElement("low_rpm")] public List<string> low_rpm = new List<string>();
    }

    public class PackCanopyMaterial
    {
        [XmlAttribute] public string slot;
        [XmlText] public string name;
    }

    public class PackSetup
    {
        [XmlAttribute] public string id;
        [XmlAttribute] public string collection;
        [XmlElement("root")] public List<string> roots = new List<string>();
        [XmlElement("channel")] public List<string> channels = new List<string>();
        [XmlElement("texture")] public List<PackTexture> textures = new List<PackTexture>();
    }

    public class PackTexture
    {
        [XmlAttribute] public string slot;
        [XmlAttribute] public string map;
        [XmlText] public string path;
    }

    /// <summary>
    /// Animated part (gear, doors, pilot, ...). A mirrored channel has no roots and clips of its own (mirror_of). Parts are nodes below
    /// the roots shown only in some setups (channels of several setups merged by the exporter because they share an armature).
    /// </summary>
    public class PackChannel
    {
        [XmlAttribute] public string id;
        [XmlAttribute] public string role;
        [XmlAttribute] public string setups;
        [XmlAttribute] public string collections;
        [XmlAttribute] public string mirror_of;
        [XmlAttribute] public string mirror_plane;
        [XmlElement("root")] public List<string> roots = new List<string>();
        [XmlElement("part")] public List<PackPart> parts = new List<PackPart>();
        [XmlElement("clip")] public List<PackClip> clips = new List<PackClip>();

        /// <summary>Part of every setup ("all"), unless a setup-specific channel of the same role replaces it.</summary>
        public bool Is_General => string.IsNullOrEmpty(setups) || setups == "all";
    }

    public class PackPart
    {
        [XmlAttribute] public string setups;
        [XmlText] public string node;

        public bool In_Setup(string setup_id)
        {
            return setup_id != null && setups != null && System.Array.IndexOf(setups.Split(' '), setup_id) >= 0;
        }
    }

    /// <summary>
    /// Clip of a channel (chapter 5.6): driven clips follow their input like Motion Time, toggles play their transition with speed (first
    /// to last frame) and speed_reverse (last to first frame), Blender action properties hh_speed / hh_speed_reverse.
    /// </summary>
    public class PackClip
    {
        [XmlAttribute] public string animation;
        [XmlAttribute] public string kind;
        [XmlAttribute] public string input;
        [XmlAttribute] public string mode;
        [XmlAttribute] public int layer;
        [XmlAttribute] public string blend;
        [XmlAttribute] public float speed = 1f;
        [XmlAttribute] public float speed_reverse = 1f;
    }

    /// <summary>Object with hh_* custom properties (hh_audio, hh_fx, ...): the properties are kept as attributes.</summary>
    public class PackAnchor
    {
        [XmlAttribute] public string node;
        [XmlAnyAttribute] public XmlAttribute[] properties;

        public string Property(string key)
        {
            if (properties == null)
                return null;
            foreach (XmlAttribute attribute in properties)
            {
                if (attribute.Name == key)
                    return attribute.Value;
            }
            return null;
        }
    }

    public class PackLight
    {
        [XmlAttribute] public string node;
        [XmlAttribute] public string type;
        [XmlAttribute] public string role;
    }
}
