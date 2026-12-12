using System;
using System.Runtime.InteropServices;
using System.Threading;
namespace CursorSwitch {
    internal static class NativeIndicator {
        // These two Windows Runtime interfaces are described in Windows' SystemSettings.DataModel.winmd.
        [ComImport, Guid("d68a97b7-4f47-4cb6-9e1f-a01c1232f755"), InterfaceType(ComInterfaceType.InterfaceIsIInspectable)]
        interface IDatabase {
            IItem GetSetting([MarshalAs(UnmanagedType.HString)] string id);
        }
        [ComImport, Guid("40c037cc-d8bf-489e-8697-d66baa3221bf"), InterfaceType(ComInterfaceType.InterfaceIsIInspectable)]
        interface IItem {
            [return: MarshalAs(UnmanagedType.HString)] string Id();
            int Type();
            [return: MarshalAs(UnmanagedType.U1)] bool Policy();
            [return: MarshalAs(UnmanagedType.U1)] bool Enabled();
            [return: MarshalAs(UnmanagedType.U1)] bool Applicable();
            [return: MarshalAs(UnmanagedType.HString)] string Description();
            [return: MarshalAs(UnmanagedType.U1)] bool Updating();
            [return: MarshalAs(UnmanagedType.IInspectable)] object GetValue([MarshalAs(UnmanagedType.HString)] string name);
            void SetValue([MarshalAs(UnmanagedType.HString)] string name, [MarshalAs(UnmanagedType.IInspectable)] object value);
        }
        [DllImport("combase.dll", CharSet=CharSet.Unicode, PreserveSig=false)]
        static extern void WindowsCreateString(string src,int length,out IntPtr h);
        [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr h);
        [DllImport("combase.dll", PreserveSig=false)]
        static extern void RoActivateInstance(IntPtr name,[MarshalAs(UnmanagedType.IUnknown)] out object instance);
        internal static bool Access(bool? enabled) {
            const string name="SystemSettings.DataModel.SettingsDatabase";
            IntPtr h; object database=null; IItem item=null;
            WindowsCreateString(name,name.Length,out h);
            try {
                RoActivateInstance(h,out database);
                item=((IDatabase)database).GetSetting("SystemSettings_Accessibility_CursorIndicator_IsEnabled");
                if(item == null) throw new InvalidOperationException("Windows text cursor setting is unavailable.");
                if(enabled.HasValue) {
                    if(item.Policy() || !item.Enabled()) throw new InvalidOperationException("Windows has disabled text cursor changes.");
                    item.SetValue("Value",enabled.Value);
                }
                for(int i=0;i<50;i++) {
                    object v=item.GetValue("Value");
                    if(v is bool && (!enabled.HasValue || (bool)v == enabled.Value)) return (bool)v;
                    Thread.Sleep(100);
                }
                throw new InvalidOperationException("Windows did not confirm the text indicator change.");
            } finally {
                if(item != null) Marshal.ReleaseComObject(item);
                if(database != null) Marshal.ReleaseComObject(database);
                WindowsDeleteString(h);
            }
        }
    }
}
