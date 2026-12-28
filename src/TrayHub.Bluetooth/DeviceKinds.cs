using TrayHub.Core;
using Windows.Devices.Bluetooth;

namespace TrayHub.Bluetooth;

internal static class DeviceKinds
{
    /// <summary>Works out what a device is from what it advertises. Reading this does not connect to it.</summary>
    public static DeviceKind Read(string id, bool isLe)
    {
        try
        {
            return isLe ? ReadLe(id) : ReadClassic(id);
        }
        catch (Exception ex)
        {
            Log.Error("Bluetooth", "Could not read a device type", ex);
            return DeviceKind.Other;
        }
    }

    private static DeviceKind ReadClassic(string id)
    {
        using BluetoothDevice? device = BluetoothDevice.FromIdAsync(id).AsTask().GetAwaiter().GetResult();
        return device?.ClassOfDevice.MajorClass switch
        {
            BluetoothMajorClass.Phone => DeviceKind.Phone,
            BluetoothMajorClass.Computer => DeviceKind.Computer,
            BluetoothMajorClass.AudioVideo => device.ClassOfDevice.MinorClass is BluetoothMinorClass.AudioVideoLoudspeaker
                or BluetoothMinorClass.AudioVideoHifiAudioDevice or BluetoothMinorClass.AudioVideoPortableAudio ? DeviceKind.Speaker : DeviceKind.Headphones,
            BluetoothMajorClass.Peripheral => device.ClassOfDevice.MinorClass switch
            {
                BluetoothMinorClass.PeripheralGamepad or BluetoothMinorClass.PeripheralJoystick => DeviceKind.Controller,
                // The keyboard and pointer flags sit above the minor class bits, so read them from the raw value.
                // Source: Bluetooth Assigned Numbers, Class of Device, peripheral major class (bits 6 and 7)
                _ => (device.ClassOfDevice.RawValue & 0x40) != 0 ? DeviceKind.Keyboard : DeviceKind.Mouse,
            },
            _ => DeviceKind.Other,
        };
    }

    private static DeviceKind ReadLe(string id)
    {
        using BluetoothLEDevice? device = BluetoothLEDevice.FromIdAsync(id).AsTask().GetAwaiter().GetResult();
        if (device is null)
        {
            return DeviceKind.Other;
        }

        ushort category = device.Appearance.Category;
        ushort sub = device.Appearance.SubCategory;
        return category == BluetoothLEAppearanceCategories.HumanInterfaceDevice
            ? sub == BluetoothLEAppearanceSubcategories.Keyboard ? DeviceKind.Keyboard
            : sub == BluetoothLEAppearanceSubcategories.Gamepad || sub == BluetoothLEAppearanceSubcategories.Joystick ? DeviceKind.Controller
            : DeviceKind.Mouse
            : category == BluetoothLEAppearanceCategories.Phone ? DeviceKind.Phone
            : category == BluetoothLEAppearanceCategories.Computer ? DeviceKind.Computer
            : DeviceKind.Other;
    }
}
