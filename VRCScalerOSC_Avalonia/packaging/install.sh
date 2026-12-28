#!/bin/sh
# Installs VRC Scaler OSC for the current user (no root needed).
# Usage: ./install.sh             install
#        ./install.sh --uninstall remove (settings in ~/.config/VRCScalerOSC are kept)
set -eu

here=$(cd "$(dirname "$0")" && pwd)
data=${XDG_DATA_HOME:-$HOME/.local/share}
app_dir=$data/VRCScalerOSC
desktop=$data/applications/VRCScalerOSC.desktop
icon=$data/icons/hicolor/256x256/apps/VRCScalerOSC.png

if [ "${1:-}" = "--uninstall" ]; then
    rm -f "$app_dir/VRCScalerOSC_Avalonia" "$desktop" "$icon"
    rmdir "$app_dir" 2>/dev/null || true
    echo "VRC Scaler OSC removed."
    exit 0
fi

mkdir -p "$app_dir" "$(dirname "$desktop")" "$(dirname "$icon")"
install -m 755 "$here/VRCScalerOSC_Avalonia" "$app_dir/VRCScalerOSC_Avalonia"
install -m 644 "$here/VRCScalerOSC.png" "$icon"
cat > "$desktop" <<EOF
[Desktop Entry]
Type=Application
Name=VRC Scaler OSC
Comment=Scale your VRChat avatar via OSC
Exec="$app_dir/VRCScalerOSC_Avalonia"
Icon=$icon
Terminal=false
Categories=Utility;
StartupWMClass=VRCScalerOSC_Avalonia
EOF
echo "Installed. Start \"VRC Scaler OSC\" from the application menu, or run:"
echo "  $app_dir/VRCScalerOSC_Avalonia"
