import Gio from 'gi://Gio';
import GLib from 'gi://GLib';
import Shell from 'gi://Shell';
import St from 'gi://St';
import {Extension} from 'resource:///org/gnome/shell/extensions/extension.js';

const IFACE = `
<node>
  <interface name="org.suwwhisper.Shell">
    <method name="FocusedWindow">
      <arg type="s" direction="out" name="json"/>
    </method>
    <method name="PrimarySelection">
      <arg type="s" direction="out" name="text"/>
    </method>
  </interface>
</node>`;

class ShellBridge {
    FocusedWindow() {
        const window = global.display.focus_window;
        if (!window)
            return JSON.stringify({app: '', wmClass: '', title: ''});
        const app = Shell.WindowTracker.get_default().get_window_app(window);
        return JSON.stringify({
            app: app?.get_id() ?? '',
            wmClass: window.get_wm_class() ?? '',
            title: window.get_title() ?? '',
        });
    }

    PrimarySelectionAsync(_params, invocation) {
        St.Clipboard.get_default().get_text(St.ClipboardType.PRIMARY, (_clipboard, text) => {
            invocation.return_value(new GLib.Variant('(s)', [text ?? '']));
        });
    }
}

export default class SuwwhisperExtension extends Extension {
    enable() {
        this._dbus = Gio.DBusExportedObject.wrapJSObject(IFACE, new ShellBridge());
        this._dbus.export(Gio.DBus.session, '/org/suwwhisper/Shell');
    }

    disable() {
        this._dbus?.unexport();
        this._dbus = null;
    }
}
