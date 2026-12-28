using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Party;
using PartyEntity = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.Core.Tests.Automation;

public sealed class MacroRecordingSessionTests
{
    [Fact]
    public void An_invalid_step_leaves_the_recording_unchanged()
    {
        var recording = new MacroRecordingSession("recording-1");

        Assert.Throws<ArgumentException>(() => recording.Record(new PartyPlanStep(PartyPlanAction.Travel)));

        Assert.Empty(recording.Actions);
        Assert.Equal(0, recording.NextActionNumber);
    }

    [Fact]
    public void Save_requires_macro_name()
    {
        var recording = new MacroRecordingSession("recording-1");

        Assert.Throws<ArgumentException>(() => recording.Save(""));
    }

    [Fact]
    public void Party_owns_automation_state()
    {
        var party = new PartyEntity("party-1", new TilePosition(0, 0));

        Assert.NotNull(party.Automation);
        Assert.Empty(party.Automation.Macros);
    }

    [Fact]
    public void Saving_duplicate_macro_id_is_rejected()
    {
        var automation = new PartyAutomation();
        automation.StartRecording("recording-1");
        automation.SaveRecording("Mining Run");
        automation.StartRecording("recording-1");

        var error = Assert.Throws<InvalidOperationException>(() => automation.SaveRecording("Mining Run Again"));

        Assert.Contains("Macro already exists", error.Message);
    }
}
