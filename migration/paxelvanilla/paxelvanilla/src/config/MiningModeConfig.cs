using System;
using ProtoBuf;

namespace paxelvanilla.src.config;

[ProtoContract]
public class MiningModeConfig
{
    [ProtoMember(1), System.ComponentModel.DefaultValue(true)] public bool Enabled = true;
    [ProtoMember(2), System.ComponentModel.DefaultValue(true)] public bool HighlightEnabled = true;
    [ProtoMember(3)] public int VeinRadius = 20;
    [ProtoMember(4)] public int VeinMaxBlocks = 256;

    public MiningModeConfig() { }
    public MiningModeConfig(MiningModeConfig? previous)
    {
        if (previous == null) return;
        Enabled = previous.Enabled;
        HighlightEnabled = previous.HighlightEnabled;
        VeinRadius = Math.Clamp(previous.VeinRadius, 1, 64);
        VeinMaxBlocks = Math.Clamp(previous.VeinMaxBlocks, 1, 4096);
    }
}
