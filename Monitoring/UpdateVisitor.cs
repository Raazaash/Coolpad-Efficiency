using LibreHardwareMonitor.Hardware;

namespace CoolpadEfficiency.Monitoring;

/// <summary>
/// Refreshes every hardware node and its sub-hardware. Calling Update() on a top level
/// hardware item does not cascade, so sub-hardware (SuperIO chips, GPU sensor blocks)
/// would keep returning stale or zeroed values without this visitor.
/// </summary>
internal sealed class UpdateVisitor : IVisitor
{
    public void VisitComputer(IComputer computer) => computer.Traverse(this);

    public void VisitHardware(IHardware hardware)
    {
        hardware.Update();

        foreach (IHardware subHardware in hardware.SubHardware)
        {
            subHardware.Accept(this);
        }
    }

    public void VisitSensor(ISensor sensor)
    {
    }

    public void VisitParameter(IParameter parameter)
    {
    }
}
