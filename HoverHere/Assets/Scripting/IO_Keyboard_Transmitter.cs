using UnityEngine;
using UnityEngine.InputSystem;

// ##################################################################################
// Keyboard transmitter: the keyboard replaces the transmitter while no gamepad or joystick is connected
// (IO_Get_Connected_Gamepads_And_Joysticks() lists it then as the only input device).
//   left stick:  E/D collective (keeps its position like a throttle stick), S/F yaw
//   right stick: numpad 8/5 pitch, numpad 4/6 roll
//   yaw and cyclic spring back to center, half deflection, full deflection with Shift
// The keys S, D and numpad 5 lose their other functions while the keyboard is the transmitter.
// ##################################################################################
public partial class Helicopter_Main : Helicopter_TimestepModel
{
    const string keyboard_transmitter_type = "Keyboard";
    const string keyboard_transmitter_hint = "E/D collective, S/F yaw, Num 8/5/4/6 cyclic, Shift full deflection, M motor";

    const float keyboard_transmitter_deflection = 0.5f; // [-] yaw and cyclic deflection without Shift
    const float keyboard_transmitter_stick_rate = 6.0f; // [1/s] yaw and cyclic move to their target with this rate
    const float keyboard_transmitter_collective_rate = 1.0f; // [1/s] collective change while E or D is held

    // channel order: collective, yaw, pitch, roll; positive: collective up, yaw counterclockwise, pitch nose up, roll right (as found by the calibration)
    readonly float[] keyboard_transmitter_channels = new float[4];
    bool keyboard_transmitter_active_old;



    // ##################################################################################
    // is the keyboard the selected input device?
    // ##################################################################################
    bool Keyboard_Transmitter_Active()
    {
        return selected_input_device_id >= 0 && selected_input_device_id < connected_input_devices_type.Count &&
               connected_input_devices_type[selected_input_device_id] == keyboard_transmitter_type;
    }
    // ##################################################################################



    // ##################################################################################
    // add the keyboard to the input device list, if no gamepad or joystick is connected
    // ##################################################################################
    void Keyboard_Transmitter_Add_Device()
    {
        if (connected_input_devices_count > 0 || Keyboard.current == null)
            return;

        connected_input_devices_id.Add(Keyboard.current.deviceId);
        connected_input_devices_names.Add(Keyboard.current.name);
        connected_input_devices_type.Add(keyboard_transmitter_type);
        connected_input_devices_count++;
    }
    // ##################################################################################



    // ##################################################################################
    // fixed channel setup of the keyboard transmitter (no calibration), switches are not used (motor with the M key)
    // ##################################################################################
    stru_Controller_Setup Keyboard_Transmitter_Setup()
    {
        stru_Controller_Setup setup = new stru_Controller_Setup
        {
            channel_collective = 0,
            channel_yaw = 1,
            channel_pitch = 2,
            channel_roll = 3
        };

        for (int c = 0; c < keyboard_transmitter_channels.Length; c++)
        {
            Channel_Settings channel = setup.list_channel_settings[c];
            channel.channel_Type = Channel_Type.is_axis;
            channel.axis_settings.direction = +1;
            channel.axis_settings.min = -1.0f;
            channel.axis_settings.max = +1.0f;
            channel.axis_settings.center = 0.0f;
        }
        return setup;
    }
    // ##################################################################################



    // ##################################################################################
    // read the keys and write the channels (called every frame while the keyboard is the transmitter)
    // ##################################################################################
    void Keyboard_Transmitter_Update(float dt)
    {
        Keyboard keyboard = Keyboard.current;
        bool keys = keyboard != null && !Is_Text_Input_Field_Focused();
        float deflection = (keys && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed)) ? 1.0f : keyboard_transmitter_deflection;

        if (keys)
        {
            float collective_change = (keyboard.eKey.isPressed ? 1.0f : 0.0f) - (keyboard.dKey.isPressed ? 1.0f : 0.0f);
            keyboard_transmitter_channels[0] = Mathf.Clamp(keyboard_transmitter_channels[0] + collective_change * keyboard_transmitter_collective_rate * dt, -1.0f, 1.0f);
        }
        Keyboard_Transmitter_Move_Stick(1, keys && keyboard.sKey.isPressed, keys && keyboard.fKey.isPressed, deflection, dt);
        Keyboard_Transmitter_Move_Stick(2, keys && keyboard.numpad5Key.isPressed, keys && keyboard.numpad8Key.isPressed, deflection, dt);
        Keyboard_Transmitter_Move_Stick(3, keys && keyboard.numpad6Key.isPressed, keys && keyboard.numpad4Key.isPressed, deflection, dt);

        for (int i = 0; i < input_channel_from_event_proccessing.Length; i++)
            input_channel_from_event_proccessing[i] = i < keyboard_transmitter_channels.Length ? keyboard_transmitter_channels[i] : 0.0f;
    }

    void Keyboard_Transmitter_Move_Stick(int channel, bool positive, bool negative, float deflection, float dt)
    {
        float target = ((positive ? 1.0f : 0.0f) - (negative ? 1.0f : 0.0f)) * deflection;
        keyboard_transmitter_channels[channel] = Mathf.MoveTowards(keyboard_transmitter_channels[channel], target, keyboard_transmitter_stick_rate * dt);
    }
    // ##################################################################################
}
