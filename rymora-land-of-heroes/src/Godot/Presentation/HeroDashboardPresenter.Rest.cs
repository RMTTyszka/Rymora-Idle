using System.Globalization;
using System.Linq;
using RymoraLandOfHeroes.Core.Common;
using RymoraLandOfHeroes.Core.Content;
using GameParty = RymoraLandOfHeroes.Core.Party.Party;

namespace RymoraLandOfHeroes.GodotAdapter.Presentation;

/// <summary>
/// The Rest row of the activity list and the map menu: free at a Safe place, and outside one it names the shelter the
/// party would use up, or the shelters it lacks.
/// </summary>
public partial class HeroDashboardPresenter
{
    /// <summary>Whether Rest is listed at <paramref name="position"/>: a Safe place is a service, anywhere else it depends on the shelter.</summary>
    private bool ListsRest(TilePosition position, bool showServices) => !_application.World.IsSafe(position) || showServices;

    /// <summary>What the Rest row says; also what the list is built again from when the party's shelters change.</summary>
    private string DescribeRest(GameParty party, TilePosition position)
    {
        if (_application.World.IsSafe(position))
        {
            return string.Empty;
        }

        return _application.FindRestShelter(party.Id) is { } shelter
            ? $"Uses {shelter.Quantity} {shelter.ItemName} · encounter chance -{shelter.ReductionPercent.ToString("0", CultureInfo.InvariantCulture)}%"
            : $"Needs {DescribeShelterOptions()}";
    }

    private string DescribeShelterOptions() => string.Join(" or ", _application.ShelterItems
        .OrderBy(item => item.Shelter!.Coverage)
        .Select(item => item.Shelter!.Coverage == ShelterCoverage.Hero ? $"a {item.Name} for each hero" : $"a {item.Name}"));
}
