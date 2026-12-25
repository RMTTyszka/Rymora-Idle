using System;
using System.Linq;
using Godot;
using RymoraLandOfHeroes.Core.Automation;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

public partial class DashboardMacroRecorder : Label
{
    private Func<TilePosition, string> _locationName = null!;
    private MacroRecordingSession? _displayedRecording;
    private int _displayedStepCount;
    private RepeatPolicy? _displayedRepeat;

    internal void Configure(Func<TilePosition, string> locationName)
    {
        Name = "RecordedSteps";
        AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _locationName = locationName;
        Hide();
    }

    internal void Sync(MacroRecordingSession? recording)
    {
        Visible = recording is not null;
        if (recording is null)
        {
            _displayedRecording = null;
            return;
        }

        var actions = recording.Actions;
        var repeat = (actions.LastOrDefault() as GatherMacroAction)?.Repeat;
        if (ReferenceEquals(recording, _displayedRecording)
            && actions.Count == _displayedStepCount && repeat == _displayedRepeat)
        {
            return;
        }

        _displayedRecording = recording;
        _displayedStepCount = actions.Count;
        _displayedRepeat = repeat;
        Text = actions.Count == 0
            ? "Travel, gather, sell or use items to record the first steps."
            : string.Join("\n", actions.Select((action, index) => $"{index + 1}. {FormatAction(action)}"));
    }

    internal string FormatAction(MacroAction? action) => action switch
    {
        MoveToMacroAction move => $"Travel to {_locationName(move.Destination)}",
        GatherMacroAction { Kind: MacroActionKind.Mine } gather => $"Mine · {RepeatPolicyUi.Describe(gather.Repeat)}",
        GatherMacroAction { Kind: MacroActionKind.Hunt } gather => $"Hunt · {RepeatPolicyUi.Describe(gather.Repeat)}",
        GatherMacroAction { Kind: MacroActionKind.Fish } gather => $"Fish · {RepeatPolicyUi.Describe(gather.Repeat)}",
        GatherMacroAction { Kind: MacroActionKind.GatherHerbs } gather => $"Gather herbs · {RepeatPolicyUi.Describe(gather.Repeat)}",
        GatherMacroAction { Kind: MacroActionKind.Tame } gather => $"Tame an animal · {RepeatPolicyUi.Describe(gather.Repeat)}",
        GatherMacroAction { Kind: MacroActionKind.TrainAnimal } gather =>
            $"Train the animal's {EnumLabels.Words(gather.ItemId ?? "focus").ToLowerInvariant()} · {RepeatPolicyUi.Describe(gather.Repeat)}",
        GatherMacroAction { Kind: MacroActionKind.Prospect } gather => $"Prospect · {RepeatPolicyUi.Describe(gather.Repeat)}",
        GatherMacroAction { ItemName: { } wood } gather => $"Cut {HeroDashboardPresenter.MaterialName(wood, MaterialKind.Wood)} · {RepeatPolicyUi.Describe(gather.Repeat)}",
        GatherMacroAction gather => $"Cut wood · {RepeatPolicyUi.Describe(gather.Repeat)}",
        SellMacroAction sell => $"Sell stack of {sell.ItemName}",
        EmptyBackpackMacroAction empty => $"Empty backpack · {BackpackLabels.Describe(empty.Conditions)}",
        UseItemMacroAction use => $"Use {use.ItemName} · Level {use.ItemLevel}",
        null => "—",
        _ => action.Kind.ToString()
    };
}
