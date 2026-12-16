#!/usr/bin/env bash
set -e

# ==============================================================================
#  myf-damx - Interactive Modular Installer with Detailed Explanations
# ==============================================================================

if [ "$EUID" -ne 0 ]; then
  echo "⚠️ Error: Please run this installation script as root (sudo)."
  exit 1
fi

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
OPT_DIR="/opt/damx"
AUTO_YES=false

if [[ "${1:-}" == "-y" || "${1:-}" == "--yes" ]]; then
  AUTO_YES=true
fi

ask_user() {
  local prompt="$1"
  local default="$2"
  if [ "$AUTO_YES" = true ]; then
    return 0
  fi

  while true; do
    read -rp "$prompt [$default]: " response
    response="${response:-$default}"
    case "$response" in
      [Yy]* ) return 0 ;;
      [Nn]* ) return 1 ;;
      * ) echo "Please answer y (yes) or n (no)." ;;
    esac
  done
}

echo "=================================================================="
echo "  🎮 myf-damx - Div Acer Manager Max Modular Installer"
echo "  Author: @bymayfe | License: GPL-3.0"
echo "=================================================================="
echo ""

# ------------------------------------------------------------------------------
# 0. Kernel Driver Check & Auto-Install
# ------------------------------------------------------------------------------
echo "🔍 Checking for required kernel driver..."
if lsmod | grep -q "linuwu_sense" || [ -d "/sys/module/linuwu_sense" ]; then
  echo "✓ linuwu_sense kernel driver is detected and active."
  echo ""
else
  echo "⚠️  Warning: 'linuwu_sense' kernel driver was not detected on your system!"
  echo "   ℹ️  What this means:"
  echo "       • DAMX relies on the 'linuwu_sense' driver (provided by myf-linuwu) to"
  echo "         communicate with the laptop's Embedded Controller (EC) and ACPI WMI."
  echo "       • Without this driver, fan speed control and thermal profiles will not function."
  echo ""
  if ask_user "👉 Automatically download, build and install 'myf-linuwu' kernel driver now?" "Y"; then
    echo "📦 Cloning and installing myf-linuwu kernel driver..."
    TMP_LINUWU_DIR="$(mktemp -d)"
    if git clone https://github.com/bymayfe/myf-linuwu.git "$TMP_LINUWU_DIR"; then
      cd "$TMP_LINUWU_DIR"
      chmod +x install.sh
      ./install.sh -y
      cd "$SCRIPT_DIR"
      rm -rf "$TMP_LINUWU_DIR"
      echo "✓ myf-linuwu kernel driver installed and activated successfully!"
    else
      echo "❌ Failed to clone myf-linuwu. Please install it manually from https://github.com/bymayfe/myf-linuwu"
    fi
  else
    echo "ℹ️  Continuing DAMX setup without driver. You can install myf-linuwu later."
  fi
  echo ""
fi

# ------------------------------------------------------------------------------
# 1. Daemon
# ------------------------------------------------------------------------------
echo "📌 [Component 1/4] Background Daemon"
echo "   ℹ️  What this does:"
echo "       • Cycles the modes with the physical key (Quiet ➔ Balanced ➔ Performance ➔ Turbo)."
echo "       • Leaves the fans on the laptop's own automatic curve in every mode."
echo "       • Switches to ECO on battery and restores all power drivers when you plug in."
echo ""
INSTALL_DAEMON=true
if ! ask_user "👉 Install DAMX Background Daemon?" "Y"; then
  INSTALL_DAEMON=false
fi
echo ""

# ------------------------------------------------------------------------------
# 2. Avalonia C# GUI
# ------------------------------------------------------------------------------
echo "📌 [Component 2/4] DivAcerManagerMax GUI (.NET 9 Avalonia)"
echo "   ℹ️  What this does:"
echo "       • Modern desktop GUI with real-time temperature, fan RPM, and sensor monitoring."
echo "       • FIXES UI desync: Physical button presses update the GUI radio buttons LIVE in real-time."
echo "       • Creates the '/usr/bin/damx' system command shortcut."
echo ""
INSTALL_GUI=true
if ! ask_user "👉 Build and install DivAcerManagerMax GUI (.NET 9)?" "Y"; then
  INSTALL_GUI=false
fi
echo ""

# ------------------------------------------------------------------------------
# 3. HWDB Keymaps
# ------------------------------------------------------------------------------
echo "📌 [Component 3/4] Hardware Keyboard Keymaps (udev hwdb)"
echo "   ℹ️  What this does:"
echo "       • Maps Fn+F8 to microphone mute and Fn+F11 / Fn+F12 to keyboard brightness."
echo "       • Turns on the microphone LED on the Nitro AN16-42 (after a reboot)."
echo "       • Maps the dedicated NitroSense key (scancode 0xf5) to prog1 for instant DAMX launching."
echo "       • Applies udev rules for Acer Nitro 16 (AN16-42 & compatible models)."
echo ""
INSTALL_HWDB=true
if ! ask_user "👉 Install Acer Nitro 16 Hardware Keymaps (Fn+F8/F11/F12 & Nitro key)?" "Y"; then
  INSTALL_HWDB=false
fi
echo ""

# ------------------------------------------------------------------------------
# 4. NitroDial Widget
# ------------------------------------------------------------------------------
echo "📌 [Component 4/4] NitroDial - KDE Plasma 6 Tray Widget"
echo "   ℹ️  What this does:"
echo "       • Switches power modes from the system tray by scrolling or with a slider."
echo "       • Shows battery, temperature and fan details and can block sleep."
echo ""
INSTALL_WIDGET=true
if ! ask_user "👉 Install the NitroDial widget (KDE Plasma 6 only)?" "Y"; then
  INSTALL_WIDGET=false
fi
echo ""

echo "=================================================================="
echo "🚀 Proceeding with installation..."
echo "=================================================================="

mkdir -p "${OPT_DIR}/daemon"
mkdir -p "${OPT_DIR}/gui"

# 1. Daemon installation
if [ "$INSTALL_DAEMON" = true ]; then
  echo "📦 [1/4] Installing DAMX Daemon & Keyboard Monitor..."
  cp -fv "${SCRIPT_DIR}/DAMM-Daemon/DAMX-Daemon.py" "${OPT_DIR}/daemon/"
  cp -fv "${SCRIPT_DIR}/DAMM-Daemon/KeyboardMonitor.py" "${OPT_DIR}/daemon/"
  cp -fv "${SCRIPT_DIR}/DAMM-Daemon/PowerSourceDetection.py" "${OPT_DIR}/daemon/"
  chmod +x "${OPT_DIR}/daemon/DAMX-Daemon.py"
  chmod +x "${OPT_DIR}/daemon/KeyboardMonitor.py"

  echo "⚙️ Configuring systemd service..."
  cat << 'EOF' > /usr/lib/systemd/system/damx-daemon.service
[Unit]
Description=DAMX Daemon for Acer laptops
After=multi-user.target

[Service]
Type=simple
ExecStart=/usr/bin/python3 /opt/damx/daemon/DAMX-Daemon.py
Restart=always
RestartSec=3

[Install]
WantedBy=multi-user.target
EOF

  systemctl daemon-reload
  systemctl enable damx-daemon.service
  systemctl restart damx-daemon.service
  echo "✓ DAMX Daemon service is active and enabled on boot."
fi

# 2. GUI compilation and deployment
if [ "$INSTALL_GUI" = true ]; then
  echo "🔨 [2/4] Building DivAcerManagerMax GUI with .NET 9..."
  cd "${SCRIPT_DIR}/DivAcerManagerMax"
  dotnet publish -c Release -r linux-x64 --self-contained false
  cp -rfv bin/Release/net9.0/linux-x64/publish/* "${OPT_DIR}/gui/"
  chmod +x "${OPT_DIR}/gui/DivAcerManagerMax"
  ln -sf "${OPT_DIR}/gui/DivAcerManagerMax" /usr/bin/damx
  echo "✓ GUI deployed. Launch anytime by typing 'damx' in your terminal."
fi

# 3. HWDB Keymaps
if [ "$INSTALL_HWDB" = true ]; then
  echo "⌨️ [3/4] Installing HWDB keymaps..."
  if [ -f "${SCRIPT_DIR}/configs/90-acer-nitro-an16.hwdb" ]; then
    cp -fv "${SCRIPT_DIR}/configs/90-acer-nitro-an16.hwdb" /etc/udev/hwdb.d/
    systemd-hwdb update || true
    udevadm trigger /dev/input/event* 2>/dev/null || true
    echo "✓ HWDB keymap installed. Log out and back in to use Fn+F8."
  fi
  # The LED setting is only known to work on this model
  if [ "$(cat /sys/class/dmi/id/product_name 2>/dev/null)" = "Nitro AN16-42" ]; then
    install -m 644 "${SCRIPT_DIR}/configs/acer-nitro-micmute-led.conf" /etc/modprobe.d/
    echo "✓ Microphone LED setting installed. It takes effect after a reboot."
  fi
fi

# 4. NitroDial widget, installed for the desktop user rather than root
if [ "$INSTALL_WIDGET" = true ]; then
  echo "🎛️ [4/4] Installing the NitroDial widget..."
  if [ -z "${SUDO_USER:-}" ] || [ "$SUDO_USER" = root ] || ! command -v kpackagetool6 >/dev/null; then
    echo "ℹ️  Skipped: needs KDE Plasma 6 and 'sudo ./install.sh' run from your own account."
  else
    # Copy first: the user may not be able to read the folder this script runs from
    WIDGET_TMP="$(mktemp -d)"
    cp -r "${SCRIPT_DIR}/widget" "$WIDGET_TMP/widget"
    chown -R "$SUDO_USER" "$WIDGET_TMP"
    if sudo -H -u "$SUDO_USER" kpackagetool6 -t Plasma/Applet -u "$WIDGET_TMP/widget" 2>/dev/null ||
       sudo -H -u "$SUDO_USER" kpackagetool6 -t Plasma/Applet -i "$WIDGET_TMP/widget"; then
      echo "✓ NitroDial installed. Log out and back in to see it in the system tray."
    else
      echo "⚠️ Could not install the NitroDial widget."
    fi
    rm -rf "$WIDGET_TMP"
  fi
fi

echo "=================================================================="
echo "✅ [myf-damx] Installation successfully completed!"
echo "📌 To launch the GUI: damx"
echo "📌 Service status: systemctl status damx-daemon.service"
echo "=================================================================="
