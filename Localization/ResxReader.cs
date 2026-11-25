using System.Xml;
using System.Xml.Linq;

namespace libQBAvalonia.Localization;

internal static class ResxReader
{
    public static Dictionary<string, string> Load(string path)
    {
        XDocument doc;
        try
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
            };

            using var reader = XmlReader.Create(path, settings);
            doc = XDocument.Load(reader);
        }
        catch (XmlException ex)
        {
            throw new ResxFormatException($"Invalid XML: {ex.Message}", ex);
        }

        var root = doc.Root;
        if (root == null || root.Name.LocalName != "root" || root.Name.Namespace != XNamespace.None)
        {
            throw new ResxFormatException("The root element must be <root>.");
        }

        var result = new Dictionary<string, string>();

        foreach (var data in root.Elements("data"))
        {
            var name = (string?)data.Attribute("name");
            if (string.IsNullOrEmpty(name))
            {
                throw new ResxFormatException("A <data> element has no name attribute.");
            }

            if (data.Attribute("type") != null || data.Attribute("mimetype") != null)
            {
                throw new ResxFormatException($"The resource \"{name}\" is not a string resource (type/mimetype is not supported).");
            }

            var value = data.Element("value");
            if (value == null)
            {
                throw new ResxFormatException($"The resource \"{name}\" has no <value> element.");
            }

            if (!result.TryAdd(name, value.Value))
            {
                throw new ResxFormatException($"The resource name \"{name}\" is duplicated.");
            }
        }

        return result;
    }
}
