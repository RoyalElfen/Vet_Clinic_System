namespace HasreVet.Modeller;

public class HataGorunumModeli
{
    public string? IstekKimligi { get; set; }

    public bool IstekKimligiGoster => !string.IsNullOrEmpty(IstekKimligi);
}
