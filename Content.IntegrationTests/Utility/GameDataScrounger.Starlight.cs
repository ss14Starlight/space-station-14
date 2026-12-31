
#nullable enable
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;
using YamlDotNet.RepresentationModel;

namespace Content.IntegrationTests.Utility;

public static partial class GameDataScrounger
{
    private static IEnumerable<string> GetPrototypeIds(YamlNode id)
    {
        if (id is YamlScalarNode { Value: { } scalarId })
        {
            yield return scalarId;
            yield break;
        }

        if (!TryGetVariants(id, out var values))
            yield break;

        foreach (var value in values.Children)
        {
            if (value is YamlScalarNode { Value: { } variantId })
                yield return variantId;
        }
    }

    private static bool TryGetVariants(YamlNode? node, [NotNullWhen(true)] out YamlSequenceNode? values)
    {
        values = node is YamlMappingNode variants && variants.Tag == $"!type:{nameof(CreateVariants)}"
            ? variants.Children.Values.OfType<YamlSequenceNode>().FirstOrDefault()
            : null;

        return values != null;
    }

    private static YamlNode? ResolveVariant(YamlNode? node, int variant)
        => TryGetVariants(node, out var values) ? values.Children[variant] : node;

    private static List<string> GetParents(YamlNode? parent)
    {
        return parent switch
        {
            null => new(),
            YamlSequenceNode parents => parents.Children.Select(x => x.AsString()).ToList(),
            _ => [parent.AsString()],
        };
    }

    private static void IndexVariants(EntityMetadata entity, YamlNode id, YamlNode? parent)
    {
        foreach (var (variant, variantId) in GetPrototypeIds(id).Index())
        {
            var variantParent = ResolveVariant(parent, variant);

            _entitiesMetaIndex![variantId] = new EntityMetadata
            {
                Id = variantId,
                Components = entity.Components.ToHashSet(),
                Parents = GetParents(variantParent),
                Abstract = entity.Abstract,
                SingleParent = variantParent is YamlScalarNode,
            };
        }
    }

    /// <summary>
    ///     Reads the paths marked as partial in Resources/PartialPrototypes, in the order the engine applies them.
    /// </summary>
    private static List<string> GetPartialPaths(string resDir)
    {
        var paths = new List<string>();
        var markerDir = $"{resDir}/PartialPrototypes";

        if (!Directory.Exists(markerDir))
            return paths;

        foreach (var marker in Directory.EnumerateFiles(markerDir, "*.yml").Order(StringComparer.Ordinal))
        {
            foreach (var entry in LoadEntries(marker))
                paths.Add(Path.GetFullPath($"{resDir}{((YamlScalarNode)entry).Value}"));
        }

        return paths;
    }

    /// <summary>
    ///     Merges partial prototypes into the already indexed ones, mirroring how the engine treats
    ///     components, parents and abstract.
    /// </summary>
    private static void ApplyPartials(List<string> partialPaths)
    {
        foreach (var path in partialPaths)
        {
            var files = Directory.Exists(path)
                ? Directory.EnumerateFiles(path, "*.yml", SearchOption.AllDirectories)
                    .OrderBy(x => x.Replace('\\', '/'), StringComparer.Ordinal)
                : Enumerable.Repeat(path, 1);

            foreach (var entry in files.SelectMany(LoadEntries))
                ApplyPartial((YamlMappingNode)entry);
        }
    }

    private static void ApplyPartial(YamlMappingNode entry)
    {
        var type = (YamlScalarNode)entry[TypeNode];
        var partialOnly = type.Tag == "!PartialOnly";
        bool? setsAbstract = entry.TryGetNode("abstract", out YamlScalarNode? abstractNode)
            ? abstractNode.Tag != "!Remove" && bool.TryParse(abstractNode.Value, out var parsed) && parsed
            : null;

        if (!_prototypeIndex!.TryGetValue(type.Value!, out var ids))
            _prototypeIndex[type.Value!] = ids = new();

        foreach (var (variant, id) in GetPrototypeIds(entry[IdNode]).Index())
        {
            bool isAbstract;

            if (type.Value == "entity")
            {
                if (!_entitiesMetaIndex!.TryGetValue(id, out var entity))
                {
                    if (partialOnly)
                        continue;

                    entity = new EntityMetadata { Id = id, Components = new(), Parents = new(), Abstract = false };
                    _entitiesMetaIndex[id] = entity;
                }

                MergeEntity(entity, entry, variant);
                entity.Abstract = isAbstract = setsAbstract ?? entity.Abstract;
            }
            else
            {
                isAbstract = setsAbstract ?? partialOnly && !ids.Contains(id);
            }

            if (isAbstract)
                ids.Remove(id);
            else if (!ids.Contains(id))
                ids.Add(id);
        }
    }

    private static void MergeEntity(EntityMetadata entity, YamlMappingNode entry, int variant)
    {
        if (entry.TryGetNode("parent", out var parent))
        {
            var variantParent = ResolveVariant(parent, variant);

            entity.SingleParent = variantParent is YamlScalarNode && (entity.SingleParent || entity.Parents.Count == 0);

            if (entity.SingleParent || parent.Tag == "!Clear")
                entity.Parents.Clear();

            entity.Parents.AddRange(GetParents(variantParent));
        }

        if (!entry.TryGetNode("components", out var componentsNode))
            return;

        if (componentsNode.Tag == "!Remove")
        {
            if (componentsNode is YamlScalarNode or YamlSequenceNode { Children.Count: 0 })
                entity.Components.Clear();

            return;
        }

        var components = (YamlSequenceNode)componentsNode;

        if (components.Tag == "!Clear")
            entity.Components.Clear();

        foreach (var component in components.Children.Cast<YamlMappingNode>())
        {
            var (key, value) = component.Children.First(x => x.Key is YamlScalarNode { Value: "type" });

            if (component.Tag == "!Remove" || key.Tag == "!Remove" || value.Tag == "!Remove")
                entity.Components.Remove(value.AsString());
            else
                entity.Components.Add(value.AsString());
        }
    }

    private static IEnumerable<YamlNode> LoadEntries(string file)
    {
        using var reader = File.OpenText(file);
        var stream = new YamlStream();
        stream.Load(reader);

        return stream.SelectMany(x => ((YamlSequenceNode)x.RootNode).Children).ToArray();
    }
}
