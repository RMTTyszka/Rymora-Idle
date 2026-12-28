using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Automation;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

public partial class DashboardMacroRecorder : Label
{
    private StepLabels _labels = null!;
    private MacroRecordingSession? _displayedRecording;
    private int _displayedStepCount;
    private MacroAction? _displayedLast;

    internal void Configure(StepLabels labels)
    {
        Name = "RecordedSteps";
        AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _labels = labels;
        Hide();
    }

    internal void Sync(GameParty party)
    {
        var recording = party.Automation.Recording;
        Visible = recording is not null;
        if (recording is null)
        {
            _displayedRecording = null;
            return;
        }

        var actions = recording.Actions;
        if (ReferenceEquals(recording, _displayedRecording)
            && actions.Count == _displayedStepCount && ReferenceEquals(actions.LastOrDefault(), _displayedLast))
        {
            return;
        }

        _displayedRecording = recording;
        _displayedStepCount = actions.Count;
        _displayedLast = actions.LastOrDefault();
        Text = actions.Count == 0
            ? "Travel and do actions to record the first steps."
            : string.Join("\n", _labels.DescribeAll(party, actions).Select((step, index) => $"{index + 1}. {step}"));
    }
}
