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
            ? "Viaje, colete ou venda para gravar as primeiras etapas."
            : string.Join("\n", actions.Select((action, index) => $"{index + 1}. {FormatAction(action)}"));
    }

    internal string FormatAction(MacroAction? action) => action switch
    {
        MoveToMacroAction move => $"Viajar para {_locationName(move.Destination)}",
        GatherMacroAction { Kind: MacroActionKind.Mine } gather => $"Minerar · {RepeatPolicyUi.FormatPortuguese(gather.Repeat)}",
        GatherMacroAction { Kind: MacroActionKind.Hunt } gather => $"Caçar · {RepeatPolicyUi.FormatPortuguese(gather.Repeat)}",
        GatherMacroAction gather => $"Cortar {HeroDashboardPresenter.MaterialName(gather.ItemName!, MaterialKind.Wood)} · {RepeatPolicyUi.FormatPortuguese(gather.Repeat)}",
        SellMacroAction sell => $"Vender lote de {HeroDashboardPresenter.MaterialName(sell.ItemName)}",
        null => "—",
        _ => action.Kind.ToString()
    };
}
