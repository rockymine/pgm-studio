using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>
/// A library part's courses are its bands. The three tables <c>room_style_course</c>, <c>roof_style_course</c> and
/// <c>storey_style_course</c> are renamed <c>*_band</c> with their keys, each one's <c>height</c> column is
/// <c>thickness</c>, and <c>room_style.storeys</c>, a count, is <c>storey_count</c>. Every rename is in place:
/// each row keeps its values, and <c>ordinal</c> keeps its direction per part.
/// </summary>
[Migration(99, "A library part's courses are its bands")]
public sealed class M0099_LibraryPartBands : Migration
{
    private static readonly string[] Owners = ["room", "roof", "storey"];

    public override void Up()
    {
        foreach (var owner in Owners)
        {
            Execute.Sql($"RENAME TABLE {owner}_style_course TO {owner}_style_band");
            Execute.Sql($"ALTER TABLE {owner}_style_band RENAME COLUMN height TO thickness, "
                        + $"RENAME INDEX ux_{owner}_style_course TO ux_{owner}_style_band, "
                        + $"RENAME INDEX ix_{owner}_style_course_style TO ix_{owner}_style_band_style");
        }
        Execute.Sql("ALTER TABLE room_style RENAME COLUMN storeys TO storey_count");
    }

    public override void Down()
    {
        Execute.Sql("ALTER TABLE room_style RENAME COLUMN storey_count TO storeys");
        foreach (var owner in Owners)
        {
            Execute.Sql($"ALTER TABLE {owner}_style_band RENAME COLUMN thickness TO height, "
                        + $"RENAME INDEX ux_{owner}_style_band TO ux_{owner}_style_course, "
                        + $"RENAME INDEX ix_{owner}_style_band_style TO ix_{owner}_style_course_style");
            Execute.Sql($"RENAME TABLE {owner}_style_band TO {owner}_style_course");
        }
    }
}
