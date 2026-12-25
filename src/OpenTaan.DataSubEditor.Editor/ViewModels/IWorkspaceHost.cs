using OpenTaan.DataSubEditor.Core.Editing;
using OpenTaan.DataSubEditor.Core.Schema;
using OpenTaan.DataSubEditor.Core.Validation;

namespace OpenTaan.DataSubEditor.Editor.ViewModels;

/// <summary>What an opened table may ask of the window it is in.</summary>
public interface IWorkspaceHost
{
    /// <summary>What the fields of a table can name, in it and in the others.</summary>
    ReferenceCatalog CatalogFor(DataSubDocument document);

    /// <summary>Shows a line in the footer.</summary>
    void Report(string message);

    /// <summary>Opens the table that holds something and selects it there.</summary>
    void GoTo(RefKind kind, uint id);
}
