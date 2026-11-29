import Clutter from 'gi://Clutter';
import Gio from 'gi://Gio';
import GLib from 'gi://GLib';
import Shell from 'gi://Shell';
import St from 'gi://St';
import {Extension} from 'resource:///org/gnome/shell/extensions/extension.js';
import * as Main from 'resource:///org/gnome/shell/ui/main.js';

const IFACE = `
<node>
  <interface name="org.suwwhisper.Shell">
    <method name="FocusedWindow">
      <arg type="s" direction="out" name="json"/>
    </method>
    <method name="PrimarySelection">
      <arg type="s" direction="out" name="text"/>
    </method>
    <method name="Toast">
      <arg type="s" direction="in" name="kind"/>
      <arg type="s" direction="in" name="text"/>
    </method>
  </interface>
</node>`;

const WHISRS_IFACE = 'org.whisrs.Overlay';
const WHISRS_PATH = '/org/whisrs/Overlay';
const BAR_COUNT = 34;
const BAR_MIN = 4;
const BAR_MAX = 22;
const TOAST_MS = 1600;
const ASK_MS = 10000;
const OVERLAY_SETTINGS = GLib.build_filenamev([GLib.get_user_state_dir(), 'suwwhisper', 'overlay.json']);
const SILENCE_DEFAULTS = {silenceStopMs: 10000, silenceLevel: 0.2, silenceShareOfPeak: 0.35, maxRecordMs: 600000};
const CHIP_GAP = 8;
const RESET_URL = 'http://127.0.0.1:8787/control/reset-daily';
const PILL_WIDTH = 264;
const ICONS = {
    recording: 'suwwhisper-mic-symbolic.svg',
    transcribing: 'suwwhisper-busy-symbolic.svg',
    ok: 'suwwhisper-done-symbolic.svg',
    warn: 'suwwhisper-warn-symbolic.svg',
};

class Pill {
    constructor(path) {
        this._path = path;
        this._state = 'idle';
        this._mode = '';
        this._level = 0;
        this._target = 0;
        this._velocity = 0;
        this._frame = 0;
        this._tickId = 0;
        this._toastId = 0;
        this._toasting = false;

        this._content = new St.BoxLayout({style_class: 'suwwhisper-content', x_align: Clutter.ActorAlign.FILL, x_expand: true});
        this.actor = new St.Bin({
            style_class: 'suwwhisper-pill',
            reactive: false,
            visible: false,
            opacity: 0,
            width: PILL_WIDTH,
            child: this._content,
            x_align: Clutter.ActorAlign.FILL,
        });
        this._icon = new St.Icon({style_class: 'suwwhisper-icon', icon_size: 18, y_align: Clutter.ActorAlign.CENTER});
        this._bars = new St.BoxLayout({style_class: 'suwwhisper-bars', y_align: Clutter.ActorAlign.CENTER, x_align: Clutter.ActorAlign.CENTER});
        this._barList = [];
        for (let i = 0; i < BAR_COUNT; i++) {
            const bar = new St.Widget({style_class: 'suwwhisper-bar', y_align: Clutter.ActorAlign.CENTER});
            bar.set_height(BAR_MIN);
            this._barList.push(bar);
            this._bars.add_child(bar);
        }
        this._label = new St.Label({style_class: 'suwwhisper-label', y_align: Clutter.ActorAlign.CENTER});
        this._label.clutter_text.ellipsize = 3;
        this._middle = new St.BoxLayout({x_align: Clutter.ActorAlign.CENTER, y_align: Clutter.ActorAlign.CENTER, x_expand: true});
        this._middle.add_child(this._bars);
        this._middle.add_child(this._label);
        this._content.add_child(this._icon);
        this._content.add_child(this._middle);
        Main.uiGroup.add_child(this.actor);

        this._ask = new St.BoxLayout({style_class: 'suwwhisper-pill suwwhisper-ask', reactive: true, visible: false, opacity: 0});
        const yes = new St.Button({style_class: 'suwwhisper-yes', label: 'Yes', can_focus: true, reactive: true});
        const no = new St.Button({style_class: 'suwwhisper-no', label: 'No', can_focus: true, reactive: true});
        yes.connect('clicked', () => {
            Gio.Subprocess.new(['curl', '-s', '-m', '2', '-X', 'POST', RESET_URL], Gio.SubprocessFlags.NONE);
            this._closeAsk();
        });
        no.connect('clicked', () => {
            this._closeAsk();
            this._toasting = false;
            if (this._state === 'idle')
                this._hide();
        });
        this._ask.add_child(yes);
        this._ask.add_child(no);
        Main.layoutManager.addTopChrome(this._ask);
        this._layoutId = Main.layoutManager.connect('monitors-changed', () => this._place());
    }

    destroy() {
        this._stopTick();
        if (this._toastId)
            GLib.Source.remove(this._toastId);
        Main.layoutManager.disconnect(this._layoutId);
        Main.layoutManager.removeChrome(this._ask);
        this._ask.destroy();
        this.actor.destroy();
    }

    setWhisrsState(state) {
        const next = String(state).toLowerCase();
        this._state = next === 'recording' || next === 'transcribing' ? next : 'idle';
        if (this._state === 'idle') {
            this._stopTick();
            if (!this._toasting)
                this._hide();
            return;
        }
        this._toasting = false;
        this._quietSince = 0;
        this._stopSent = false;
        this._peak = 0;
        this._recordingSince = GLib.get_monotonic_time() / 1000;
        this._silence = this._readSilenceSettings();
        this._show(this._state, '');
        this._startTick();
    }

    setLevel(level) {
        this._target = Math.max(0, Math.min(1, Number(level) || 0));
    }

    toast(kind, text) {
        if (kind === 'mode') {
            this._mode = text;
            return;
        }
        this._toasting = true;
        this._stopTick();
        const asking = kind === 'ask';
        this._show(kind === 'ok' ? 'ok' : 'warn', text);
        if (asking)
            this._openAsk();
        else
            this._closeAsk();
        if (this._toastId)
            GLib.Source.remove(this._toastId);
        this._toastId = GLib.timeout_add(GLib.PRIORITY_DEFAULT, asking ? ASK_MS : TOAST_MS, () => {
            this._toastId = 0;
            this._toasting = false;
            this._closeAsk();
            if (this._state === 'idle')
                this._hide();
            return GLib.SOURCE_REMOVE;
        });
    }

    _show(kind, text) {
        for (const name of ['recording', 'transcribing', 'ok', 'warn'])
            this._icon.remove_style_class_name(`suwwhisper-${name}`);
        this._icon.add_style_class_name(`suwwhisper-${kind}`);
        this._icon.gicon = Gio.icon_new_for_string(`${this._path}/icons/${ICONS[kind]}`);
        this._bars.visible = kind === 'recording' || kind === 'transcribing';
        this._label.text = text;
        this._label.visible = text.length > 0;
        const appearing = !this.actor.visible;
        this.actor.visible = true;
        this._place();
        if (appearing) {
            this.actor.set_pivot_point(0.5, 1.0);
            this.actor.scale_x = 0.85;
            this.actor.scale_y = 0.85;
        }
        this.actor.ease({opacity: 255, scale_x: 1, scale_y: 1, duration: 140, mode: Clutter.AnimationMode.EASE_OUT_BACK});
    }

    _openAsk() {
        this._ask.visible = true;
        this._place();
        this._ask.ease({opacity: 255, duration: 140, mode: Clutter.AnimationMode.EASE_OUT_QUAD});
    }

    _closeAsk() {
        if (!this._ask.visible)
            return;
        this._ask.ease({
            opacity: 0,
            duration: 100,
            mode: Clutter.AnimationMode.EASE_IN_QUAD,
            onComplete: () => {
                this._ask.visible = false;
                this._place();
            },
        });
    }

    _hide() {
        this.actor.ease({
            opacity: 0,
            scale_x: 0.9,
            scale_y: 0.9,
            duration: 120,
            mode: Clutter.AnimationMode.EASE_IN_QUAD,
            onComplete: () => {
                if (this._state === 'idle' && !this._toasting)
                    this.actor.visible = false;
            },
        });
    }

    _place() {
        const monitor = Main.layoutManager.primaryMonitor;
        if (!monitor)
            return;
        const width = PILL_WIDTH;
        const [, height] = this.actor.get_preferred_height(width);
        const [, askWidth] = this._ask.visible ? this._ask.get_preferred_width(-1) : [0, 0];
        const x = Math.floor(monitor.x + (monitor.width - width) / 2);
        const y = Math.floor(monitor.y + monitor.height - height - 64);
        this.actor.set_position(x, y);
        if (this._ask.visible) {
            const [, askHeight] = this._ask.get_preferred_height(askWidth);
            this._ask.set_position(x + width + CHIP_GAP, y + Math.floor((height - askHeight) / 2));
        }
    }

    _startTick() {
        if (this._tickId)
            return;
        let last = GLib.get_monotonic_time() / 1000;
        this._tickId = GLib.timeout_add(GLib.PRIORITY_DEFAULT, 16, () => {
            const now = GLib.get_monotonic_time() / 1000;
            const dt = Math.min(0.1, (now - last) / 1000);
            last = now;
            this._velocity += ((this._target - this._level) * 380 - this._velocity * 30) * dt;
            this._level = Math.max(0, Math.min(1, this._level + this._velocity * dt));
            this._frame++;
            this._stopOnSilence(now);
            this._drawBars();
            return GLib.SOURCE_CONTINUE;
        });
    }

    _readSilenceSettings() {
        try {
            const [, bytes] = GLib.file_get_contents(OVERLAY_SETTINGS);
            return {...SILENCE_DEFAULTS, ...JSON.parse(new TextDecoder().decode(bytes))};
        } catch {
            return SILENCE_DEFAULTS;
        }
    }

    _stopOnSilence(now) {
        if (this._state !== 'recording' || this._stopSent)
            return;
        if (this._silence.maxRecordMs > 0 && now - this._recordingSince >= this._silence.maxRecordMs) {
            this._stopSent = true;
            console.log(`suwwhisper: the spend limit allows ${this._silence.maxRecordMs} ms, stopping whisrs`);
            Gio.Subprocess.new([GLib.build_filenamev([GLib.get_home_dir(), '.local', 'bin', 'whisrs']), 'toggle'], Gio.SubprocessFlags.NONE);
            return;
        }
        if (!(this._silence.silenceStopMs > 0))
            return;
        this._peak = Math.max(this._peak, this._target);
        const threshold = Math.max(this._silence.silenceLevel, this._peak * this._silence.silenceShareOfPeak);
        if (this._target >= threshold) {
            this._quietSince = 0;
            return;
        }
        this._quietSince ||= now;
        if (now - this._quietSince < this._silence.silenceStopMs)
            return;
        this._stopSent = true;
        console.log(`suwwhisper: ${Math.round((now - this._quietSince) / 1000)} s of silence (threshold ${threshold.toFixed(2)}), stopping whisrs`);
        const whisrs = GLib.build_filenamev([GLib.get_home_dir(), '.local', 'bin', 'whisrs']);
        Gio.Subprocess.new([whisrs, 'toggle'], Gio.SubprocessFlags.NONE);
    }

    _stopTick() {
        if (this._tickId)
            GLib.Source.remove(this._tickId);
        this._tickId = 0;
        this._level = 0;
        this._velocity = 0;
    }

    _drawBars() {
        const middle = (BAR_COUNT - 1) / 2;
        for (let i = 0; i < BAR_COUNT; i++) {
            const taper = 0.35 + 0.65 * Math.cos(((i - middle) / BAR_COUNT) * Math.PI);
            let amount;
            if (this._state === 'recording') {
                const shimmer = 0.65 + 0.35 * Math.sin(this._frame / 4 + i * 1.7) * Math.cos(this._frame / 7 - i * 0.9);
                amount = Math.min(1, this._level * 1.6 * taper * shimmer);
            } else {
                const wave = (Math.sin(this._frame / 5 - i * 0.45) + 1) / 2;
                amount = 0.15 + 0.55 * wave * taper;
            }
            this._barList[i].set_height(Math.round(BAR_MIN + amount * (BAR_MAX - BAR_MIN)));
        }
    }
}

class ShellBridge {
    constructor(pill) {
        this._pill = pill;
    }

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

    Toast(kind, text) {
        this._pill.toast(kind, text);
    }
}

export default class SuwwhisperExtension extends Extension {
    enable() {
        this._pill = new Pill(this.path);
        this._dbus = Gio.DBusExportedObject.wrapJSObject(IFACE, new ShellBridge(this._pill));
        this._dbus.export(Gio.DBus.session, '/org/suwwhisper/Shell');
        this._signals = [
            Gio.DBus.session.signal_subscribe(null, WHISRS_IFACE, 'StateChanged', WHISRS_PATH, null,
                Gio.DBusSignalFlags.NONE, (_c, _s, _p, _i, _n, parameters) => {
                    const [state] = parameters.deep_unpack();
                    this._pill.setWhisrsState(state);
                }),
            Gio.DBus.session.signal_subscribe(null, WHISRS_IFACE, 'LevelChanged', WHISRS_PATH, null,
                Gio.DBusSignalFlags.NONE, (_c, _s, _p, _i, _n, parameters) => {
                    const [level] = parameters.deep_unpack();
                    this._pill.setLevel(level);
                }),
        ];
    }

    disable() {
        for (const id of this._signals ?? [])
            Gio.DBus.session.signal_unsubscribe(id);
        this._signals = [];
        this._dbus?.unexport();
        this._dbus = null;
        this._pill?.destroy();
        this._pill = null;
    }
}
