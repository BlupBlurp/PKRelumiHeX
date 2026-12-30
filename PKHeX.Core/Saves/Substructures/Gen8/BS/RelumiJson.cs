using System;
using System.Text.Json.Nodes;

namespace PKHeX.Core;

/// <summary>
/// Shared compare-before-write helpers for JSON-backed Relumi blocks.
/// </summary>
internal static class RelumiJson
{
    /// <summary>
    /// Writes an int field only when the value changes; a missing parent is created only for a non-default value.
    /// </summary>
    public static bool SetInt(SAVRelumi sav, JsonObject? parent, Func<JsonObject> ensure, string key, int value, int fallback = 0)
    {
        if (SAVRelumi.ReadInt(parent?[key], fallback) == value)
            return false;
        ensure()[key] = JsonValue.Create(value);
        sav.State.Edited = true;
        return true;
    }

    /// <summary>
    /// Writes a long field only when the value changes; a missing parent is created only for a non-default value.
    /// </summary>
    public static bool SetInt64(SAVRelumi sav, JsonObject? parent, Func<JsonObject> ensure, string key, long value, long fallback = 0)
    {
        if (SAVRelumi.ReadInt64(parent?[key], fallback) == value)
            return false;
        ensure()[key] = JsonValue.Create(value);
        sav.State.Edited = true;
        return true;
    }

    /// <summary>
    /// Writes a uint field only when the value changes; a missing parent is created only for a non-default value.
    /// </summary>
    public static bool SetUInt32(SAVRelumi sav, JsonObject? parent, Func<JsonObject> ensure, string key, uint value, uint fallback = 0)
    {
        if (SAVRelumi.ReadUInt32(parent?[key], fallback) == value)
            return false;
        ensure()[key] = JsonValue.Create(value);
        sav.State.Edited = true;
        return true;
    }

    /// <summary>
    /// Writes a ulong field only when the value changes; a missing parent is created only for a non-default value.
    /// </summary>
    public static bool SetUInt64(SAVRelumi sav, JsonObject? parent, Func<JsonObject> ensure, string key, ulong value, ulong fallback = 0)
    {
        if (SAVRelumi.ReadUInt64(parent?[key], fallback) == value)
            return false;
        ensure()[key] = JsonValue.Create(value);
        sav.State.Edited = true;
        return true;
    }

    /// <summary>
    /// Writes a bool field only when the value changes; a missing parent is created only for a non-default value.
    /// </summary>
    public static bool SetBool(SAVRelumi sav, JsonObject? parent, Func<JsonObject> ensure, string key, bool value, bool fallback = false)
    {
        if (SAVRelumi.ReadBool(parent?[key], fallback) == value)
            return false;
        ensure()[key] = JsonValue.Create(value);
        sav.State.Edited = true;
        return true;
    }

    /// <summary>
    /// Writes a float field only when the value changes; a missing parent is created only for a non-default value.
    /// </summary>
    public static bool SetSingle(SAVRelumi sav, JsonObject? parent, Func<JsonObject> ensure, string key, float value, float fallback = 0)
    {
        if (SAVRelumi.ReadSingle(parent?[key], fallback) == value)
            return false;
        ensure()[key] = JsonValue.Create(value);
        sav.State.Edited = true;
        return true;
    }

    /// <summary>
    /// Writes a string field only when the value changes; a missing parent is created only for a non-default value.
    /// </summary>
    public static bool SetString(SAVRelumi sav, JsonObject? parent, Func<JsonObject> ensure, string key, string value)
    {
        if (SAVRelumi.ReadString(parent?[key]) == value)
            return false;
        ensure()[key] = JsonValue.Create(value);
        sav.State.Edited = true;
        return true;
    }

    /// <summary>
    /// Ensures a nested JSON object exists under the given key.
    /// </summary>
    public static JsonObject EnsureObject(JsonObject parent, string key)
    {
        if (parent[key] is JsonObject obj)
            return obj;
        obj = new JsonObject();
        parent[key] = obj;
        return obj;
    }

    /// <summary>
    /// Ensures a JSON array exists under the given key, using the supplied factory for a new array.
    /// </summary>
    public static JsonArray EnsureArray(JsonObject parent, string key, Func<JsonArray> factory)
    {
        if (parent[key] is JsonArray array)
            return array;
        array = factory();
        parent[key] = array;
        return array;
    }
}
