// El menú del clic derecho de Windows (el mismo del Explorador: Abrir con, Copiar, Enviar a, Eliminar,
// Propiedades, lo que agregan otros programas…) para un archivo o carpeta. Es el menú clásico de Windows,
// el que en Windows 11 sale con «Mostrar más opciones».
using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Interop;

static class MenuShell
{
    [ComImport, Guid("000214E6-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellFolder
    {
        [PreserveSig] int ParseDisplayName(IntPtr hwnd, IntPtr pbc, [MarshalAs(UnmanagedType.LPWStr)] string name, IntPtr pchEaten, out IntPtr ppidl, IntPtr attrs);
        [PreserveSig] int EnumObjects(IntPtr hwnd, int flags, out IntPtr ppenum);
        [PreserveSig] int BindToObject(IntPtr pidl, IntPtr pbc, ref Guid riid, out IntPtr ppv);
        [PreserveSig] int BindToStorage(IntPtr pidl, IntPtr pbc, ref Guid riid, out IntPtr ppv);
        [PreserveSig] int CompareIDs(IntPtr lParam, IntPtr pidl1, IntPtr pidl2);
        [PreserveSig] int CreateViewObject(IntPtr hwnd, ref Guid riid, out IntPtr ppv);
        [PreserveSig] int GetAttributesOf(uint cidl, IntPtr apidl, ref uint rgfInOut);
        [PreserveSig] int GetUIObjectOf(IntPtr hwnd, uint cidl, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] apidl, ref Guid riid, IntPtr rgfReserved, out IntPtr ppv);
        [PreserveSig] int GetDisplayNameOf(IntPtr pidl, uint flags, IntPtr pName);
        [PreserveSig] int SetNameOf(IntPtr hwnd, IntPtr pidl, [MarshalAs(UnmanagedType.LPWStr)] string name, uint flags, out IntPtr ppidlOut);
    }

    [ComImport, Guid("000214E4-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IContextMenu
    {
        [PreserveSig] int QueryContextMenu(IntPtr hmenu, uint index, uint first, uint last, uint flags);
        [PreserveSig] int InvokeCommand(ref INVOKE info);
        [PreserveSig] int GetCommandString(UIntPtr cmd, uint tipo, IntPtr reserved, StringBuilder nombre, uint max);
    }

    [ComImport, Guid("000214F4-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IContextMenu2
    {
        [PreserveSig] int QueryContextMenu(IntPtr hmenu, uint index, uint first, uint last, uint flags);
        [PreserveSig] int InvokeCommand(ref INVOKE info);
        [PreserveSig] int GetCommandString(UIntPtr cmd, uint tipo, IntPtr reserved, StringBuilder nombre, uint max);
        [PreserveSig] int HandleMenuMsg(uint msg, IntPtr w, IntPtr l);
    }

    [ComImport, Guid("BCFCE0A0-EC17-11D0-8D10-00A0C90F2719"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IContextMenu3
    {
        [PreserveSig] int QueryContextMenu(IntPtr hmenu, uint index, uint first, uint last, uint flags);
        [PreserveSig] int InvokeCommand(ref INVOKE info);
        [PreserveSig] int GetCommandString(UIntPtr cmd, uint tipo, IntPtr reserved, StringBuilder nombre, uint max);
        [PreserveSig] int HandleMenuMsg(uint msg, IntPtr w, IntPtr l);
        [PreserveSig] int HandleMenuMsg2(uint msg, IntPtr w, IntPtr l, out IntPtr resultado);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct INVOKE
    {
        public int cbSize;
        public int fMask;
        public IntPtr hwnd;
        public IntPtr lpVerb;
        public IntPtr lpParameters;
        public IntPtr lpDirectory;
        public int nShow;
        public int dwHotKey;
        public IntPtr hIcon;
        public IntPtr lpTitle;
        public IntPtr lpVerbW;
        public IntPtr lpParametersW;
        public IntPtr lpDirectoryW;
        public IntPtr lpTitleW;
        public int x, y;
    }

    [StructLayout(LayoutKind.Sequential)] struct PUNTO { public int X, Y; }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHParseDisplayName(string name, IntPtr pbc, out IntPtr pidl, uint sfgaoIn, out uint sfgaoOut);
    [DllImport("shell32.dll")] static extern int SHBindToParent(IntPtr pidl, ref Guid riid, out IntPtr ppv, out IntPtr ppidlLast);
    [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr h);
    [DllImport("user32.dll")] static extern int TrackPopupMenuEx(IntPtr h, uint flags, int x, int y, IntPtr hwnd, IntPtr tpm);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out PUNTO p);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("ole32.dll")] static extern void CoTaskMemFree(IntPtr p);

    const uint PRIMERO = 1, ULTIMO = 0x7FFF;
    const uint CMF_NORMAL = 0, CMF_EXPLORE = 0x4, CMF_CANRENAME = 0x10, CMF_EXTENDEDVERBS = 0x100;
    const uint TPM_RETURNCMD = 0x100, TPM_RIGHTBUTTON = 0x2;
    const int CMIC_MASK_UNICODE = 0x4000, CMIC_MASK_PTINVOKE = 0x20000000, CMIC_MASK_SHIFT_DOWN = 0x10000000, CMIC_MASK_CONTROL_DOWN = 0x40000000;
    const uint GCS_VERBW = 4;

    // El último menú se guarda un rato: algunas extensiones terminan su trabajo después de InvokeCommand.
    static object vivo;

    // Muestra el menú en el puntero, ejecuta lo elegido y devuelve su verbo («delete», «copy», «rename»…),
    // "" si lo elegido no tiene nombre, o null si no se eligió nada. «rename» no se ejecuta: lo hace quien llama.
    public static string Mostrar(HwndSource dueño, string ruta, bool extendido)
    {
        if (dueño == null || string.IsNullOrEmpty(ruta)) return null;
        IntPtr pidl = IntPtr.Zero, pCarpeta = IntPtr.Zero, pMenu = IntPtr.Zero, hmenu = IntPtr.Zero;
        HwndSourceHook gancho = null;
        try
        {
            uint attrs;
            if (SHParseDisplayName(ruta, IntPtr.Zero, out pidl, 0, out attrs) != 0 || pidl == IntPtr.Zero) return null;
            Guid iidCarpeta = typeof(IShellFolder).GUID, iidMenu = typeof(IContextMenu).GUID;
            IntPtr hijo;
            if (SHBindToParent(pidl, ref iidCarpeta, out pCarpeta, out hijo) != 0) return null;
            var carpeta = (IShellFolder)Marshal.GetObjectForIUnknown(pCarpeta);
            IntPtr hwnd = dueño.Handle;
            if (carpeta.GetUIObjectOf(hwnd, 1, new[] { hijo }, ref iidMenu, IntPtr.Zero, out pMenu) != 0 || pMenu == IntPtr.Zero) return null;
            var menu = (IContextMenu)Marshal.GetObjectForIUnknown(pMenu);
            var menu2 = menu as IContextMenu2;
            var menu3 = menu as IContextMenu3;

            hmenu = CreatePopupMenu();
            uint flags = CMF_NORMAL | CMF_EXPLORE | CMF_CANRENAME | (extendido ? CMF_EXTENDEDVERBS : 0);
            if (menu.QueryContextMenu(hmenu, 0, PRIMERO, ULTIMO, flags) < 0) return null;

            // Los submenús (Abrir con, Enviar a…) se llenan al abrirse: sus mensajes tienen que llegarle al menú.
            gancho = (IntPtr h, int msg, IntPtr w, IntPtr l, ref bool listo) =>
            {
                if (msg == 0x117 || msg == 0x2B || msg == 0x2C || msg == 0x120)   // INITMENUPOPUP, DRAWITEM, MEASUREITEM, MENUCHAR
                {
                    try
                    {
                        if (menu3 != null) { IntPtr r; if (menu3.HandleMenuMsg2((uint)msg, w, l, out r) == 0) { listo = true; return r; } }
                        else if (menu2 != null && menu2.HandleMenuMsg((uint)msg, w, l) == 0) { listo = true; return IntPtr.Zero; }
                    }
                    catch { }
                }
                return IntPtr.Zero;
            };
            dueño.AddHook(gancho);

            PUNTO p;
            GetCursorPos(out p);
            SetForegroundWindow(hwnd);   // sin esto el menú no se cierra al hacer clic fuera
            int cmd = TrackPopupMenuEx(hmenu, TPM_RETURNCMD | TPM_RIGHTBUTTON, p.X, p.Y, hwnd, IntPtr.Zero);
            PostMessage(hwnd, 0, IntPtr.Zero, IntPtr.Zero);
            if (cmd <= 0) return null;

            var sb = new StringBuilder(260);
            string verbo = "";
            try { if (menu.GetCommandString((UIntPtr)(uint)(cmd - PRIMERO), GCS_VERBW, IntPtr.Zero, sb, 260) == 0) verbo = sb.ToString(); }
            catch { }
            if (string.Equals(verbo, "rename", StringComparison.OrdinalIgnoreCase)) return "rename";

            var info = new INVOKE();
            info.cbSize = Marshal.SizeOf(typeof(INVOKE));
            info.fMask = CMIC_MASK_UNICODE | CMIC_MASK_PTINVOKE;
            if (extendido) info.fMask |= CMIC_MASK_SHIFT_DOWN;
            if ((System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) != 0) info.fMask |= CMIC_MASK_CONTROL_DOWN;
            info.hwnd = hwnd;
            info.lpVerb = (IntPtr)(cmd - (int)PRIMERO);
            info.lpVerbW = (IntPtr)(cmd - (int)PRIMERO);
            info.nShow = 1;   // SW_SHOWNORMAL
            info.x = p.X; info.y = p.Y;
            Topes.Despertar(60000);   // lo que el menú haga (pegar, borrar, comprimir) corre dentro de Lateral: un minuto sin reposo
            menu.InvokeCommand(ref info);
            vivo = menu;
            return verbo;
        }
        catch { return null; }
        finally
        {
            if (gancho != null) dueño.RemoveHook(gancho);
            if (hmenu != IntPtr.Zero) DestroyMenu(hmenu);
            if (pMenu != IntPtr.Zero) Marshal.Release(pMenu);
            if (pCarpeta != IntPtr.Zero) Marshal.Release(pCarpeta);
            if (pidl != IntPtr.Zero) CoTaskMemFree(pidl);
        }
    }
}
