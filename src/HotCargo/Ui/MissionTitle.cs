using Cosmoteer.Modes.Career.Missions;

namespace HotCargo.Ui;

/// <summary>
/// A mission title is XML: a chain stage title carries a color tag (Chains.ChainStageReward.Tag).
/// Put <see cref="Xml"/> into XML text as is, never escaped. Use <see cref="Plain(Mission)"/> where nothing renders XML: logs, telemetry, plain labels.
/// </summary>
public static class MissionTitle
{
    /// <summary>Text sprite prefix: hc_mission_&lt;metatype ID&gt; (mod/ux/actions.rules).</summary>
    public const string IconPrefix = "hc_mission_";

    public static string Xml(Mission m) => m.Name.Text;

    public static string Plain(Mission m) => Plain(m.Name.Text);

    /// <summary>XML text without tags and with entities decoded.</summary>
    public static string Plain(string xml) => System.Net.WebUtility.HtmlDecode(UxKit.StripXml(xml));
}
