# Privacy Policy – VRC Scaler OSC (Android)

Effective date: December 31, 2026 | [繁體中文](../zh-TW/PRIVACY.md)

This policy covers the VRC Scaler OSC application for standalone Android headsets, published by phone2345.

**In short:** the developer does not collect, receive, store, sell or share any of your data. The application has no account, no ads, no analytics and no server of its own. It does not contact any server on the internet.

## Data the application processes

The application changes the height of your avatar in VRChat. For this it exchanges the following data with VRChat over your headset's internal connection or your local network:

| Data | Purpose | Kept |
|---|---|---|
| Avatar ID, avatar height and avatar parameters | To know the current and the default height, and to react to your avatar menu | In memory only, until the application closes |
| Positions of your head and wrists, and controller button states or hand gestures | Gesture scaling: the distance between your hands sets the height | In memory only, until the application closes |
| VRChat camera settings and position | Functions of the avatar menu that control the VRChat camera | In memory only, until the application closes |

VRChat sends the head and wrist positions only if you allow it in VRChat's own settings.

## Data stored on your headset

- **Settings**: height limits, scaling times and rates, ports, network address, and your choices for automatic closing and sounds.
- **System log**: status messages, height limits and error details, in the log of the operating system. The system overwrites it regularly. The developer cannot read it.

## Network use

- The application announces itself on your local network (mDNS), so that VRChat can find it. The announcement contains a random service name, a port number and an internal address. It does not contain your name, your account or your avatar.
- It looks for VRChat in the same way. If VRChat is running on another device in the same local network with OSC turned on, the application may read the avatar data listed above from that device too.
- Data is sent to the address in the settings file. This is your own headset unless you change it.

What VRChat itself does with your data, for example showing your height to other players, is covered by [VRChat's privacy policy](https://hello.vrchat.com/privacy).

## Deleting your data

The developer has no data about you, so there is nothing to request from the developer. To delete everything stored on your headset, uninstall the application. This removes its settings.

## Children

The application is intended for users aged 13 and over. It does not knowingly process data of younger children.

## Contact and changes

Send questions or requests about privacy through [GitHub Issues](https://github.com/phone2345/VRCScalerOSC/issues). Issues are public, so please do not include personal data.

If this policy changes, the new version is published on this page with a new effective date. Earlier versions remain visible in the history of the project.
