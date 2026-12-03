using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Threading;
using Daycord.Desktop.ViewModels;

namespace Daycord.Desktop.Views;

public partial class TaskDetailsDescriptionView : UserControl
{
    private TaskDetailsViewModel? _viewModel;
    private bool _attached;

    public TaskDetailsDescriptionView()
    {
        InitializeComponent();

        AttachedToVisualTree += (_, _) =>
        {
            _attached = true;
            ConnectViewModel();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            _attached = false;
            ConnectViewModel();
        };
        DataContextChanged += (_, _) => ConnectViewModel();
    }

    private void ConnectViewModel()
    {
        var viewModel = _attached ? DataContext as TaskDetailsViewModel : null;
        if (ReferenceEquals(_viewModel, viewModel))
            return;

        if (_viewModel is not null)
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;

        _viewModel = viewModel;
        if (viewModel is not null)
            viewModel.PropertyChanged += OnViewModelPropertyChanged;

        RenderPreview();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_viewModel is not { } viewModel)
            return;

        if (e.PropertyName == nameof(TaskDetailsViewModel.IsPreviewMode))
        {
            RenderPreview();
            var target = viewModel.IsPreviewMode ? (Control)EditDescriptionButton : MarkdownInput;
            if (viewModel.IsLoaded)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (_attached && ReferenceEquals(_viewModel, viewModel) &&
                        target.IsEffectivelyVisible && target.IsEffectivelyEnabled)
                        target.Focus();
                }, DispatcherPriority.Loaded);
            }
        }
        else if (viewModel.IsPreviewMode && e.PropertyName == nameof(TaskDetailsViewModel.DescriptionMarkdown))
        {
            RenderPreview();
        }
    }

    private void RenderPreview() =>
        NativeMarkdownPreview.Render(
            PreviewBlocks,
            _viewModel is { IsPreviewMode: true } viewModel ? viewModel.DescriptionMarkdown : null);
}
