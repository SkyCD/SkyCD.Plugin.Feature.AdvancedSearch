namespace SkyCD.Plugin.Feature.AdvancedSearch.Models;

/// <summary>A catalog value that can be filtered.</summary>
public enum AdvancedCatalogField
{
    /// <summary>Name,</summary>
    Name,
    /// <summary>FullPath,</summary>
    FullPath,
    /// <summary>Extension,</summary>
    Extension,
    /// <summary>DocumentType,</summary>
    DocumentType,
    /// <summary>SizeBytes,</summary>
    SizeBytes,
    /// <summary>Status,</summary>
    Status,
    /// <summary>CustomProperty,</summary>
    CustomProperty,
    /// <summary>Metadata,</summary>
    Metadata,
    /// <summary>A field supplied by an enabled catalog feature plugin.</summary>
    Contributed,
    /// <summary>Matches Quick Find catalog paths and searchable fields.</summary>
    QuickFind
}
