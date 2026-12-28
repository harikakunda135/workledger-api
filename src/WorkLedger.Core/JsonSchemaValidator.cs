using System.Text.Json;

namespace WorkLedger.Core;

public static class JsonSchemaValidator
{
    public static bool IsValidJson(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static IReadOnlyList<string> ValidateSchema(string schemaJson)
    {
        try
        {
            using var document = JsonDocument.Parse(schemaJson);
            var errors = new List<string>();
            ValidateSchema(document.RootElement, errors);
            return errors;
        }
        catch (JsonException)
        {
            return ["SchemaJson must be valid JSON."];
        }
    }

    public static IReadOnlyList<string> Validate(string payloadJson, string schemaJson)
    {
        var schemaErrors = ValidateSchema(schemaJson);
        if (schemaErrors.Count > 0)
            return schemaErrors;

        using var payloadDocument = JsonDocument.Parse(payloadJson);
        using var schemaDocument = JsonDocument.Parse(schemaJson);
        var errors = new List<string>();
        var payload = payloadDocument.RootElement;
        if (payload.ValueKind != JsonValueKind.Object)
            return ["Payload must be a JSON object."];

        var schema = schemaDocument.RootElement;
        if (schema.TryGetProperty("properties", out var properties))
        {
            if (schema.TryGetProperty("required", out var required))
            {
                foreach (var field in required.EnumerateArray())
                    ValidateRequired(payload, field.GetString()!, errors);
            }

            foreach (var property in properties.EnumerateObject())
            {
                if (payload.TryGetProperty(property.Name, out var value)
                    && value.ValueKind != JsonValueKind.Null)
                {
                    ValidateProperty(property.Name, value, property.Value, errors);
                }
            }
        }
        else
        {
            ValidateLegacyFields(payload, schema.GetProperty("fields"), errors);
        }

        return errors;
    }

    private static void ValidateSchema(JsonElement schema, List<string> errors)
    {
        if (schema.ValueKind != JsonValueKind.Object)
        {
            errors.Add("Schema must be a JSON object.");
            return;
        }

        var hasProperties = schema.TryGetProperty("properties", out var properties);
        var hasFields = schema.TryGetProperty("fields", out var fields);
        if (hasProperties == hasFields)
        {
            errors.Add("Schema must define either properties or legacy fields.");
            return;
        }

        foreach (var property in schema.EnumerateObject())
        {
            if (property.Name is not ("type" or "properties" or "required" or "fields" or "title" or "description"))
                errors.Add($"Unsupported schema keyword '{property.Name}'.");
        }

        if (schema.TryGetProperty("type", out var rootType)
            && (rootType.ValueKind != JsonValueKind.String || rootType.GetString() != "object"))
            errors.Add("Schema type must be object.");

        if (hasFields)
        {
            if (schema.TryGetProperty("required", out _))
                errors.Add("Legacy fields must declare required on individual fields.");
            ValidateLegacySchema(fields, errors);
            return;
        }

        if (properties.ValueKind != JsonValueKind.Object || !properties.EnumerateObject().Any())
        {
            errors.Add("Schema properties must be a non-empty object.");
            return;
        }

        if (schema.TryGetProperty("required", out var required))
        {
            if (required.ValueKind != JsonValueKind.Array)
                errors.Add("Schema required must be an array of property names.");
            else
            {
                foreach (var field in required.EnumerateArray())
                {
                    if (field.ValueKind != JsonValueKind.String
                        || string.IsNullOrWhiteSpace(field.GetString())
                        || !properties.TryGetProperty(field.GetString()!, out _))
                        errors.Add("Each required field must name a defined property.");
                }
            }
        }

        foreach (var property in properties.EnumerateObject())
            ValidatePropertySchema(property.Name, property.Value, errors);
    }

    private static void ValidatePropertySchema(string name, JsonElement schema, List<string> errors)
    {
        if (schema.ValueKind != JsonValueKind.Object)
        {
            errors.Add($"Schema for '{name}' must be an object.");
            return;
        }

        var type = "string";
        if (schema.TryGetProperty("type", out var typeElement))
        {
            if (typeElement.ValueKind != JsonValueKind.String
                || typeElement.GetString() is not ("string" or "number" or "integer" or "boolean" or "array"))
            {
                errors.Add($"Schema for '{name}' has an unsupported type.");
                return;
            }
            type = typeElement.GetString()!;
        }

        foreach (var keyword in schema.EnumerateObject())
        {
            var valid = keyword.Name switch
            {
                "type" or "title" or "description" => true,
                "minimum" or "maximum" => type is "number" or "integer"
                    && keyword.Value.ValueKind == JsonValueKind.Number
                    && keyword.Value.TryGetDouble(out var number) && double.IsFinite(number),
                "minLength" or "maxLength" => type == "string" && IsNonNegativeInteger(keyword.Value),
                "minItems" => type == "array" && IsNonNegativeInteger(keyword.Value),
                "format" => type == "string" && keyword.Value.ValueKind == JsonValueKind.String
                    && keyword.Value.GetString() is "email" or "date" or "date-time",
                "enum" => type == "string" && keyword.Value.ValueKind == JsonValueKind.Array
                    && keyword.Value.EnumerateArray().Any()
                    && keyword.Value.EnumerateArray().All(item => item.ValueKind == JsonValueKind.String),
                "items" => type == "array" && keyword.Value.ValueKind == JsonValueKind.Object
                    && keyword.Value.EnumerateObject().Count() == 1
                    && keyword.Value.TryGetProperty("type", out var itemType)
                    && itemType.ValueKind == JsonValueKind.String && itemType.GetString() == "string",
                _ => false
            };
            if (!valid)
                errors.Add($"Schema for '{name}' has an unsupported or invalid '{keyword.Name}' constraint.");
        }

        if (type is "number" or "integer"
            && schema.TryGetProperty("minimum", out var minimum)
            && schema.TryGetProperty("maximum", out var maximum)
            && minimum.ValueKind == JsonValueKind.Number && maximum.ValueKind == JsonValueKind.Number
            && minimum.TryGetDouble(out var min) && maximum.TryGetDouble(out var max) && min > max)
            errors.Add($"Schema for '{name}' has a minimum greater than its maximum.");
        if (type == "string"
            && schema.TryGetProperty("minLength", out var minLength)
            && schema.TryGetProperty("maxLength", out var maxLength)
            && IsNonNegativeInteger(minLength) && IsNonNegativeInteger(maxLength)
            && minLength.GetInt32() > maxLength.GetInt32())
            errors.Add($"Schema for '{name}' has a minLength greater than its maxLength.");
    }

    private static bool IsNonNegativeInteger(JsonElement value) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) && number >= 0;

    private static void ValidateLegacySchema(JsonElement fields, List<string> errors)
    {
        if (fields.ValueKind != JsonValueKind.Array || !fields.EnumerateArray().Any())
        {
            errors.Add("Legacy fields must be a non-empty array.");
            return;
        }

        foreach (var field in fields.EnumerateArray())
        {
            if (field.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(field.GetString()))
                continue;

            if (field.ValueKind != JsonValueKind.Object
                || !field.TryGetProperty("name", out var name)
                || name.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(name.GetString())
                || !field.TryGetProperty("type", out var type)
                || type.ValueKind != JsonValueKind.String
                || type.GetString() is not ("text" or "textarea" or "select" or "date" or "number" or "currency"))
            {
                errors.Add("Each legacy field must be a name or a supported field definition.");
                continue;
            }

            foreach (var keyword in field.EnumerateObject())
            {
                var valid = keyword.Name switch
                {
                    "name" or "type" => true,
                    "label" => keyword.Value.ValueKind == JsonValueKind.String,
                    "required" => keyword.Value.ValueKind is JsonValueKind.True or JsonValueKind.False,
                    "options" => type.GetString() == "select"
                        && keyword.Value.ValueKind == JsonValueKind.Array
                        && keyword.Value.EnumerateArray().Any()
                        && keyword.Value.EnumerateArray().All(item => item.ValueKind == JsonValueKind.String),
                    _ => false
                };
                if (!valid)
                    errors.Add($"Legacy field '{name.GetString()}' has an unsupported or invalid '{keyword.Name}' constraint.");
            }
            if (type.GetString() == "select" && !field.TryGetProperty("options", out _))
                errors.Add($"Legacy select field '{name.GetString()}' requires options.");
        }
    }

    private static void ValidateLegacyFields(JsonElement payload, JsonElement fields, List<string> errors)
    {
        foreach (var field in fields.EnumerateArray())
        {
            if (field.ValueKind == JsonValueKind.String)
            {
                var name = field.GetString()!;
                if (!name.Contains("dependent", StringComparison.OrdinalIgnoreCase))
                    ValidateRequired(payload, name, errors);
                continue;
            }

            var fieldName = field.GetProperty("name").GetString()!;
            if (field.TryGetProperty("required", out var required) && required.GetBoolean())
                ValidateRequired(payload, fieldName, errors);
            if (!payload.TryGetProperty(fieldName, out var value) || value.ValueKind == JsonValueKind.Null)
                continue;

            var type = field.GetProperty("type").GetString();
            var valid = type switch
            {
                "number" or "currency" => value.ValueKind == JsonValueKind.Number,
                _ => value.ValueKind == JsonValueKind.String
            };
            if (!valid)
            {
                errors.Add($"Field '{fieldName}' has an invalid value type.");
                continue;
            }

            if (type == "date" && !DateOnly.TryParse(value.GetString(), out _))
                errors.Add($"Field '{fieldName}' must be a valid date.");
            if (type == "select" && !field.GetProperty("options").EnumerateArray()
                .Any(option => option.GetString() == value.GetString()))
                errors.Add($"Field '{fieldName}' contains an unsupported value.");
        }
    }

    private static void ValidateRequired(JsonElement payload, string name, List<string> errors)
    {
        if (!payload.TryGetProperty(name, out var value)
            || value.ValueKind == JsonValueKind.Null
            || (value.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(value.GetString())))
            errors.Add($"Field '{name}' is required.");
    }

    private static void ValidateProperty(string name, JsonElement value, JsonElement schema, List<string> errors)
    {
        var type = schema.TryGetProperty("type", out var typeElement) ? typeElement.GetString() : "string";
        var validType = type switch
        {
            "string" => value.ValueKind == JsonValueKind.String,
            "number" or "integer" => value.ValueKind == JsonValueKind.Number,
            "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
            "array" => value.ValueKind == JsonValueKind.Array,
            _ => false
        };
        if (!validType)
        {
            errors.Add($"Field '{name}' must be a {type}.");
            return;
        }

        if (type is "number" or "integer")
        {
            if (!value.TryGetDouble(out var number) || !double.IsFinite(number))
            {
                errors.Add($"Field '{name}' must be a finite number.");
                return;
            }
            if (type == "integer" && number % 1 != 0)
                errors.Add($"Field '{name}' must be an integer.");
            if (schema.TryGetProperty("minimum", out var minimum) && number < minimum.GetDouble())
                errors.Add($"Field '{name}' must be at least {minimum.GetDouble()}.");
            if (schema.TryGetProperty("maximum", out var maximum) && number > maximum.GetDouble())
                errors.Add($"Field '{name}' must be at most {maximum.GetDouble()}.");
        }

        if (type == "string")
        {
            var text = value.GetString()!;
            if (schema.TryGetProperty("minLength", out var minimumLength) && text.Length < minimumLength.GetInt32())
                errors.Add($"Field '{name}' must contain at least {minimumLength.GetInt32()} characters.");
            if (schema.TryGetProperty("maxLength", out var maximumLength) && text.Length > maximumLength.GetInt32())
                errors.Add($"Field '{name}' must contain no more than {maximumLength.GetInt32()} characters.");
            if (schema.TryGetProperty("format", out var format))
            {
                if (format.GetString() == "email" && !text.Contains('@'))
                    errors.Add($"Field '{name}' must be a valid email address.");
                if (format.GetString() == "date" && !DateOnly.TryParse(text, out _))
                    errors.Add($"Field '{name}' must be a valid date.");
                if (format.GetString() == "date-time" && !DateTimeOffset.TryParse(text, out _))
                    errors.Add($"Field '{name}' must be a valid date and time.");
            }
            if (schema.TryGetProperty("enum", out var options)
                && !options.EnumerateArray().Any(option => option.GetString() == text))
                errors.Add($"Field '{name}' contains an unsupported value.");
        }

        if (type == "array")
        {
            if (schema.TryGetProperty("minItems", out var minimumItems) && value.GetArrayLength() < minimumItems.GetInt32())
                errors.Add($"Field '{name}' must contain at least {minimumItems.GetInt32()} item(s).");
            if (schema.TryGetProperty("items", out _)
                && value.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.String))
                errors.Add($"Field '{name}' must contain only strings.");
        }
    }
}
