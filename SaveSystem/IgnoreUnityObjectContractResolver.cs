using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using System.Reflection;

namespace SaveSystem
{
    public class IgnoreUnityObjectContractResolver : DefaultContractResolver
    {
        protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization)
        {
            JsonProperty property = base.CreateProperty(member, memberSerialization);

            if (typeof(UnityEngine.Object).IsAssignableFrom(property.PropertyType))
            {
                property.Ignored = true;
            }

            return property;
        }
    }
}