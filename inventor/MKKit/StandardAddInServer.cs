using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Inventor;

namespace MKKit
{
    /// <summary>Add-in MK Kit: tao tab "MK Kit" tren ribbon Part va Assembly.</summary>
    [Guid("a7803c2c-00ad-4ff2-a0e4-1a1a26b656fc")]
    [ComVisible(true)]
    public class StandardAddInServer : ApplicationAddInServer
    {
        public const string ClientId = "{a7803c2c-00ad-4ff2-a0e4-1a1a26b656fc}";
        private Inventor.Application _app;
        private ButtonDefinition _btnExport;

        public void Activate(ApplicationAddInSite site, bool firstTime)
        {
            _app = site.Application;
            var defs = _app.CommandManager.ControlDefinitions;

            _btnExport = defs.AddButtonDefinition(
                "Xuất cho\nViewer", "MKKit_XuatChoViewer",
                CommandTypesEnum.kQueryOnlyCmdType, ClientId,
                "Xuất mô hình (.obj) và iProperties (.json) cho MK Model Viewer",
                "Xuất cho MK Model Viewer\nTạo <Tên>.obj và <Tên>.json cạnh file đang mở.");
            _btnExport.OnExecute += ctx => RunSafe(() => ViewerExporter.Run(_app));

            foreach (var ribbonName in new[] { "Part", "Assembly" })
            {
                try
                {
                    Ribbon ribbon = _app.UserInterfaceManager.Ribbons[ribbonName];
                    RibbonTab tab = FindTab(ribbon, "MKKit_Tab_" + ribbonName)
                                    ?? ribbon.RibbonTabs.Add("MK Kit", "MKKit_Tab_" + ribbonName, ClientId, "", false, false);
                    RibbonPanel panel = FindPanel(tab, "MKKit_Panel_Viewer_" + ribbonName)
                                        ?? tab.RibbonPanels.Add("Viewer", "MKKit_Panel_Viewer_" + ribbonName, ClientId, "", false);
                    panel.CommandControls.AddButton(_btnExport, true, true, "", false);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine("MKKit ribbon " + ribbonName + ": " + ex.Message);
                }
            }
        }

        private static RibbonTab FindTab(Ribbon r, string id)
        {
            foreach (RibbonTab t in r.RibbonTabs) if (t.InternalName == id) return t;
            return null;
        }

        private static RibbonPanel FindPanel(RibbonTab t, string id)
        {
            foreach (RibbonPanel p in t.RibbonPanels) if (p.InternalName == id) return p;
            return null;
        }

        private static void RunSafe(Action a)
        {
            try { a(); }
            catch (Exception ex) { MessageBox.Show("Lỗi: " + ex.Message, "MK Kit"); }
        }

        public void Deactivate()
        {
            if (_btnExport != null) { Marshal.ReleaseComObject(_btnExport); _btnExport = null; }
            _app = null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        public void ExecuteCommand(int commandID) { }
        public object Automation => null;
    }
}
