using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

namespace Helpdesk.Api.Common;

public static class JsonDefaults
{
    // Единая настройка JSON для ответов API
    public static void Apply(JsonSerializerSettings s)
    {
        s.ContractResolver = new CamelCasePropertyNamesContractResolver();
        s.Converters.Add(new StringEnumConverter());
    }

    public static readonly JsonSerializerSettings Settings = Create();

    private static JsonSerializerSettings Create()
    {
        var s = new JsonSerializerSettings();
        Apply(s);
        return s;
    }
}