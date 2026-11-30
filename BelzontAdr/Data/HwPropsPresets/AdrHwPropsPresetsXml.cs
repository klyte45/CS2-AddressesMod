using System;
using System.Collections.Generic;
using System.Xml.Serialization;

namespace BelzontAdr
{
    [XmlRoot("AdrHwPropsPresets")]
    public class AdrHwPropsPresetsDocumentXml
    {
        [XmlAttribute("schemaVersion")]
        public int SchemaVersion { get; set; } = AdrHwPropsPresetsMapper.SchemaVersion;

        [XmlElement("Kind")]
        public List<AdrHwPropsPresetsKindXml> Kinds { get; set; } = new();
    }

    public class AdrHwPropsPresetsKindXml
    {
        [XmlAttribute("kind")]
        public string Kind { get; set; }

        [XmlElement("Preset")]
        public List<AdrHwPropsPresetsPresetXml> Presets { get; set; } = new();
    }

    public class AdrHwPropsPresetsPresetXml
    {
        [XmlAttribute("displayName")]
        public string DisplayName { get; set; }

        [XmlAttribute("mbst")]
        public string Mbst { get; set; }

        [XmlAttribute("customPrefabName")]
        public string CustomPrefabName { get; set; }

        [XmlAttribute("customPrefabType")]
        public string CustomPrefabType { get; set; }

        [XmlAttribute("displayInformation")]
        public string DisplayInformation { get; set; }

        [XmlAttribute("numericCustomParam1")]
        public string NumericCustomParam1 { get; set; }

        [XmlAttribute("numericCustomParam2")]
        public string NumericCustomParam2 { get; set; }

        [XmlAttribute("pylonCount")]
        public byte PylonCount { get; set; }

        [XmlAttribute("pylonSpacing")]
        public float PylonSpacing { get; set; }

        [XmlAttribute("pylonMaterial")]
        public string PylonMaterial { get; set; }

        [XmlAttribute("pylonFormat")]
        public string PylonFormat { get; set; }

        [XmlAttribute("pylonHeight")]
        public float PylonHeight { get; set; }

        [XmlAttribute("posX")]
        public float PosX { get; set; }

        [XmlAttribute("posY")]
        public float PosY { get; set; }

        [XmlAttribute("posZ")]
        public float PosZ { get; set; }

        [XmlAttribute("rotX")]
        public float RotX { get; set; }

        [XmlAttribute("rotY")]
        public float RotY { get; set; }

        [XmlAttribute("rotZ")]
        public float RotZ { get; set; }

        public bool ShouldSerializeDisplayName() => !string.IsNullOrEmpty(DisplayName);
        public bool ShouldSerializeMbst() => !string.IsNullOrEmpty(Mbst);
        public bool ShouldSerializeCustomPrefabName() => !string.IsNullOrEmpty(CustomPrefabName);
        public bool ShouldSerializeCustomPrefabType() => !string.IsNullOrEmpty(CustomPrefabType);
        public bool ShouldSerializeDisplayInformation() => !string.IsNullOrEmpty(DisplayInformation);
        public bool ShouldSerializeNumericCustomParam1() => !string.IsNullOrEmpty(NumericCustomParam1);
        public bool ShouldSerializeNumericCustomParam2() => !string.IsNullOrEmpty(NumericCustomParam2);
        public bool ShouldSerializePylonCount() => PylonCount != 0;
        public bool ShouldSerializePylonSpacing() => PylonSpacing != 0f;
        public bool ShouldSerializePylonMaterial() => !string.IsNullOrEmpty(PylonMaterial);
        public bool ShouldSerializePylonFormat() => !string.IsNullOrEmpty(PylonFormat);
        public bool ShouldSerializePylonHeight() => PylonHeight != 0f;
        public bool ShouldSerializePosX() => PosX != 0f;
        public bool ShouldSerializePosY() => PosY != 0f;
        public bool ShouldSerializePosZ() => PosZ != 0f;
        public bool ShouldSerializeRotX() => RotX != 0f;
        public bool ShouldSerializeRotY() => RotY != 0f;
        public bool ShouldSerializeRotZ() => RotZ != 0f;
    }
}