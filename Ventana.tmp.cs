// (provisional, fase 1) La ventana de Ajustes llega en la fase 2.
using System.Windows;
using System.Windows.Controls;
class VentanaAjustes : Window
{
    public VentanaAjustes(Barra b) { Title = "Lateral"; Width = 300; Height = 120; Content = new TextBlock { Text = "Ajustes: fase 2", Margin = new Thickness(20) }; }
    public void Rehacer() { }
    public void MostrarActualizacion(string r) { }
}
