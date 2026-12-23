using PgmStudio.Pgm;

namespace PgmStudio.Export.Tests;

/// <summary>The least map PGM loads, a spawn for observers and nothing else, as the document an import stores.</summary>
public static class BareMap
{
    /// <summary>The document, with more parts of a <c>map.xml</c> beside the spawn.</summary>
    public static Dictionary<string, object?> Doc(string more = "") => Serializer.ToDict(MapParser.ParseXmlString($"""
        <map proto="1.5.1"><name>m</name><version>1.0.0</version><objective>o</objective>{more}
        <spawns><default><region><point>0,10,0</point></region></default><spawn><region><point>5,10,0</point></region></spawn></spawns></map>
        """));
}
