public interface IWeaponReloadable
{
    bool CanFire();
    void NotifyShotFired();
    void PlayDryFireClick();
    string GetAmmoStatusText();
    void SimulatorQuickCycle();
}

