using System;
using System.Text.Json.Nodes;

namespace PKHeX.Core;

/// <summary>
/// JSON-backed record block for Relumi saves (<c>record.records[0].record[30]</c>).
/// </summary>
public sealed class RecordRelumi(SAVRelumi sav) : IRecordStatStorage
{
    public const int RecordIndexCount = Record8b.RecordIndexCount;
    public const int RecordCount = Record8b.RecordCount;
    public const int RecordMaxValue = Record8b.RecordMaxValue;

    private SAVRelumi SAV { get; } = sav;

    public int Count => RecordCount;

    private JsonArray? ActiveRecord
    {
        get
        {
            if (SAV.SaveData["record"] is not JsonObject record)
                return null;
            if (record["records"] is not JsonArray records || records.Count == 0)
                return null;
            if (records[0] is not JsonObject entry)
                return null;
            return entry["record"] as JsonArray;
        }
    }

    private static void Validate(int recordID)
    {
        if ((uint)recordID >= RecordCount)
            throw new ArgumentOutOfRangeException(nameof(recordID), recordID, $"Expected a number below {RecordCount}.");
    }

    private static JsonArray CreateEmptyRecordArray()
    {
        var array = new JsonArray();
        for (int i = 0; i < RecordCount; i++)
            array.Add(JsonValue.Create(0));
        return array;
    }

    private static JsonObject CreateRecordEntry() => new() { ["record"] = CreateEmptyRecordArray() };

    // Create the canonical 12x30 record block only when an edit writes a non-default value.
    private JsonArray EnsureActiveRecord()
    {
        var save = SAV.SaveData;
        if (save["record"] is not JsonObject record)
        {
            record = new JsonObject();
            save["record"] = record;
        }
        if (record["records"] is not JsonArray records)
        {
            records = new JsonArray();
            for (int i = 0; i < RecordIndexCount; i++)
                records.Add(CreateRecordEntry());
            record["records"] = records;
        }
        while (records.Count < RecordIndexCount)
            records.Add(CreateRecordEntry());
        if (records[0] is not JsonObject entry)
        {
            entry = CreateRecordEntry();
            records[0] = entry;
        }
        if (entry["record"] is not JsonArray array)
        {
            array = CreateEmptyRecordArray();
            entry["record"] = array;
        }
        return array;
    }

    public int GetRecord(int recordID)
    {
        Validate(recordID);
        var array = ActiveRecord;
        int value = array is not null && recordID < array.Count ? SAVRelumi.ReadInt(array[recordID], 0) : 0;
        if (recordID != 0)
            value = Math.Min(Record8b.GetMax(recordID), value);
        return value;
    }

    public void SetRecord(int recordID, int value)
    {
        Validate(recordID);
        if (recordID != 0)
            value = Math.Min(RecordMaxValue, value);

        var array = ActiveRecord;
        if (array is not null && recordID < array.Count && SAVRelumi.TryReadInt(array[recordID], out var current) && current == value)
            return;
        if (array is null && value == 0)
            return;
        if (array is not null && recordID >= array.Count && value == 0)
            return;

        array = EnsureActiveRecord();
        while (array.Count <= recordID)
            array.Add(JsonValue.Create(0));
        array[recordID] = JsonValue.Create(value);
        SAV.State.Edited = true;
    }

    public void AddRecord(int recordID, int count = 1) => SetRecord(recordID, GetRecord(recordID) + count);
}
