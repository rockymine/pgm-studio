using PgmStudio.Build.Place;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.World;

namespace PgmStudio.Build.Builder;

/// <summary>Colours every tile that says <c>team</c> from the land under it.</summary>
internal static class TeamColouring
{
    private const string Layer = "piece";

    /// <summary>Colours the tiles and answers the places of those that said <c>team</c>.</summary>
    public static IReadOnlySet<BlockPlace> Apply(BuildSite site, MapIntent intent)
    {
        var tiles = Contents.Tiles(site.World).Where(BlockTiles.SaysTeam).ToList();
        var figures = Contents.Figures(site.World).Where(StandEntities.SaysTeam).ToList();
        if (tiles.Count == 0 && figures.Count == 0) return new HashSet<BlockPlace>();
        var images = new Dictionary<(string Layer, int X, int Z), int>();
        var places = tiles.Select(tile => (Tile: tile, At: BlockTiles.PlaceOf(tile))).ToList();
        foreach (var (_, at) in places)
            if (site.Log.BlockAt(at.X, at.Y, at.Z)?.Piece is { } piece) images[(Layer, at.X, at.Z)] = piece.Image;
        var teamAt = TeamTerritory.DamageAt(site.Terrain.SurfaceTop.Keys, intent, new HashSet<string> { Layer }, images);
        foreach (var (tile, at) in places) BlockTiles.Colour(tile, teamAt(Layer, at.X, at.Z));
        foreach (var figure in figures)
        {
            var (x, z) = StandEntities.ColumnOf(figure);
            StandEntities.Colour(figure, teamAt(Layer, x, z));
        }
        return places.Select(place => place.At).ToHashSet();
    }
}
