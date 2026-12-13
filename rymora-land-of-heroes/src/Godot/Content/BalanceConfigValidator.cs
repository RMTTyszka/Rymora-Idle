using System;
using Godot;

namespace RymoraLandOfHeroes.GodotAdapter.Content;

[Tool]
public partial class BalanceConfigValidator : RefCounted
{
    public string ValidateJson(string json)
    {
        try
        {
            JsonGameContentLoader.LoadDefault(json);
            return string.Empty;
        }
        catch (Exception error)
        {
            return error.Message;
        }
    }
}
