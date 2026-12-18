using CommunityToolkit.Mvvm.ComponentModel;

namespace Botica.App.ViewModels;

/// <summary>Mensaje de resultado que la vista muestra en verde (éxito) o rojo (error).</summary>
public abstract partial class ViewModelBase : ObservableObject
{
    [ObservableProperty]
    private string mensaje = string.Empty;

    [ObservableProperty]
    private bool mensajeEsError;

    protected void Error(string texto)
    {
        MensajeEsError = true;
        Mensaje = texto;
    }

    protected void Exito(string texto)
    {
        MensajeEsError = false;
        Mensaje = texto;
    }
}
