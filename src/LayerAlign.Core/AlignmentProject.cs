using System.Collections.ObjectModel;

namespace LayerAlign.Core;

public sealed class AlignmentProject
{
    public ObservableCollection<ImageLayer> Layers { get; set; } = [];
}
