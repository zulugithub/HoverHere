// ##################################################################################
// Free RC helicopter Simulator
// 20.01.2020 
// Copyright (c) zulu
//
// Unity c# code
// ##################################################################################
//
// scale effect on mass
//  Example mass zylinder
//  m = pi*r^2*h = pi*(r*s)^2*(h*s) ==>
//  m = pi*r^2*h  *  (s^3)
// 
// scale effect on inertia
//  Example inertia zylinder around z-axis, s: scale:
//  Iz = 0.5*m*r^2 = 0.5*(pi*r^2*h)*r^2 = 0.5*(pi*(r*s)^2*(h*s))*(r*s)^2 ==> 
//  Iz = 0.5*(pi*r^2*h)*r^2 * (s^5) 
// 
//
//
//
//
//
// ##################################################################################
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.IO;
using System.Xml.Serialization;
using System;
using Common;


namespace Parameter
{

    // ##################################################################################
    // paramter structur setup
    // ##################################################################################
    [Serializable]
    public class stru_hint
    {
        /// <summary> Place for hints </summary>
        public string hint { get; set; } // 
        /// <summary> Comment shonw on parameter UI </summary>
        public string comment { get; set; } // 
        /// <summary> Phyiscal unit of the parameter </summary>
        public string unit { get; set; } // 
        /// <summary> Is the value calulated from other values (true) or a user input (false)  </summary>
        public bool calculated { get; set; }
        /// <summary> Shows parameter as overlay during sim to allow faster manipulation </summary>
        public bool show_in_sim { get; set; }
        /// <summary> if true, then save this variable under PlayerPrefs </summary>
        public bool save_under_player_prefs { get; set; }

        public stru_hint()
        {
            hint = "not set";
            comment = "not set";
            unit = "not set";
            calculated = false;
            show_in_sim = false;
            save_under_player_prefs = false;
        }
    }
    [Serializable]
    public class stru_bool : stru_hint
    {
        public bool val { get; set; }
    }
    [Serializable]
    public class stru_int : stru_hint
    {
        public int val { get; set; }
        public int min { get; set; }
        public int max { get; set; }
    }
    [Serializable]
    public class stru_float : stru_hint
    {
        public float val { get; set; }
        public float min { get; set; }
        public float max { get; set; }
    }
    [Serializable]
    public class stru_Vector3 : stru_hint
    {
        public Vector3 vect3 { get; set; }
    }
    [Serializable]
    public class stru_Vector3_list : stru_hint
    {
        public List<Vector3> vect3 { get; set; }
    }
    [Serializable]
    public class stru_list : stru_hint // dropdown
    {
        public List<string> str { get; set; }
        public int val { get; set; }
    }

    [Serializable]
    public class stru_audio
    {
        public stru_float master_sound_volume { get; set; } // [%]
        public stru_float commentator_audio_source_volume { get; set; }  // [%]
        public stru_float crash_audio_source_volume { get; set; }  // [%]

        public stru_audio()
        {
            master_sound_volume = new stru_float();
            commentator_audio_source_volume = new stru_float();
            crash_audio_source_volume = new stru_float();

            master_sound_volume.val = 100.00f;
            master_sound_volume.min = 0.000f;
            master_sound_volume.max = 100.0f;
            master_sound_volume.hint = "Master audio volume";
            master_sound_volume.comment = "";
            master_sound_volume.unit = "%";
            master_sound_volume.save_under_player_prefs = true;

            commentator_audio_source_volume.val = 70.00f;
            commentator_audio_source_volume.min = 0.000f;
            commentator_audio_source_volume.max = 100.0f;
            commentator_audio_source_volume.hint = "Commentator's audio volume";
            commentator_audio_source_volume.comment = "";
            commentator_audio_source_volume.unit = "%";
            commentator_audio_source_volume.save_under_player_prefs = true;

            crash_audio_source_volume.val = 40.00f;
            crash_audio_source_volume.min = 0.000f;
            crash_audio_source_volume.max = 100.0f;
            crash_audio_source_volume.hint = "Crash audio volume";
            crash_audio_source_volume.comment = "";
            crash_audio_source_volume.unit = "%";
            crash_audio_source_volume.save_under_player_prefs = true;
        }
    }

    [Serializable]
    public class stru_camera
    {
        public stru_float stiffness { get; set; } // [-]
        public stru_bool auto_zoom { get; set; } // [-]
        public stru_float fov { get; set; } // [deg]
        public stru_float shaking { get; set; } // [%]
        public stru_float xr_zoom_factor { get; set; } // []
        public stru_float keep_ground_visible { get; set; } // [deg]

        public stru_camera()
        {
            stiffness = new stru_float();
            auto_zoom = new stru_bool();
            fov = new stru_float();
            shaking = new stru_float();
            xr_zoom_factor = new stru_float();
            keep_ground_visible = new stru_float();

            stiffness.val = 10.0f;
            stiffness.min = 0.0f;
            stiffness.max = 20f;
            stiffness.hint = "Stiffness of the camera-helicopter following rotation";
            stiffness.comment = "";
            stiffness.unit = "-";
            stiffness.save_under_player_prefs = true;

            auto_zoom.val = true;
            auto_zoom.hint = "Automatically zooms camera";
            auto_zoom.comment = "";
            auto_zoom.unit = "-";
            auto_zoom.save_under_player_prefs = true;

            fov.val = 30f;
            fov.min = 1f;
            fov.max = 80.0f;
            fov.hint = "The field of view of the camera.";
            fov.comment = "";
            fov.unit = "deg";
            fov.save_under_player_prefs = true;

            shaking.val = 100f;
            shaking.min = 0f;
            shaking.max = 500f;
            shaking.hint = "Imitates the pilot's motion.";
            shaking.comment = "";
            shaking.unit = "%";
            shaking.save_under_player_prefs = true;

            xr_zoom_factor.val = 1.01f;
            xr_zoom_factor.min = 1f;
            xr_zoom_factor.max = 2f;
            xr_zoom_factor.hint = "Zooms the XR projection in virtual reality mode";
            xr_zoom_factor.comment = "";
            xr_zoom_factor.unit = "-";
            xr_zoom_factor.save_under_player_prefs = true;

            keep_ground_visible.val = 6f;
            keep_ground_visible.min = 1f;
            keep_ground_visible.max = 2f;
            keep_ground_visible.hint = "Try to keep horizont visible.";
            keep_ground_visible.comment = "";
            keep_ground_visible.unit = "deg";
            keep_ground_visible.save_under_player_prefs = true;

            
        }
    }

    [Serializable]
    public class stru_gameplay
    {
        public stru_bool show_pilot { get; set; } // 
        public stru_bool show_fps { get; set; } // 
        public stru_float delay_after_reset { get; set; } // [sec] deactivate user input duration after reset  
        public stru_bool wheel_brake_on_after_heli_change { get; set; } // 
        public stru_bool limit_mouse_to_game { get; set; } // 

        public stru_gameplay()
        {
            show_pilot = new stru_bool();
            show_fps = new stru_bool();
            delay_after_reset = new stru_float();
            wheel_brake_on_after_heli_change = new stru_bool();
            limit_mouse_to_game = new stru_bool();


            show_pilot.val = true;
            show_pilot.hint = "Show pilot with transmitter";
            show_pilot.comment = "";
            show_pilot.unit = "-";
            show_pilot.save_under_player_prefs = true;

            show_fps.val = false;
            show_fps.hint = "Show frame rate";
            show_fps.comment = "";
            show_fps.unit = "-";
            show_fps.save_under_player_prefs = true;

            delay_after_reset.val = 1f;
            delay_after_reset.max = 5.00f;
            delay_after_reset.min = 0.00f;
            delay_after_reset.hint = "Deactivates user input after resetting helicopter for this amount of time.";
            delay_after_reset.comment = "";
            delay_after_reset.unit = "sec";
            delay_after_reset.save_under_player_prefs = true;

            wheel_brake_on_after_heli_change.val = true;
            wheel_brake_on_after_heli_change.hint = "Enable wheel brake automatically after helicopter change";
            wheel_brake_on_after_heli_change.comment = "";
            wheel_brake_on_after_heli_change.unit = "-";
            wheel_brake_on_after_heli_change.save_under_player_prefs = true;

            limit_mouse_to_game.val = true;
            limit_mouse_to_game.hint = "Limit the mouse movement to the game window.";
            limit_mouse_to_game.comment = "";
            limit_mouse_to_game.unit = "-";
            limit_mouse_to_game.save_under_player_prefs = true;

        }
    }

    [Serializable]
    public class stru_graphic_settings
    {
        public stru_bool rotor_disk_complexity { get; set; } // [0,1]
        public stru_float rotor_disk_transparency { get; set; } // [0...1]
        //public stru_float rotor_blade_transparency { get; set; } // [0...1]

        public stru_graphic_settings()
        {
            rotor_disk_complexity = new stru_bool();
            rotor_disk_transparency = new stru_float();
            //rotor_blade_transparency = new stru_float();

            rotor_disk_complexity.val = true;
            rotor_disk_complexity.hint = "Rotor disk simple (false) oder complex (true) model";
            rotor_disk_complexity.comment = "";
            rotor_disk_complexity.unit = "-";
            rotor_disk_complexity.save_under_player_prefs = true;

            rotor_disk_transparency.val = 0.92f;
            rotor_disk_transparency.min = 0f;
            rotor_disk_transparency.max = 1f;
            rotor_disk_transparency.hint = "Rotor disk transparency factor (1: full transparent)";
            rotor_disk_transparency.comment = "";
            rotor_disk_transparency.unit = "(0...1)";
            rotor_disk_transparency.save_under_player_prefs = true;

            //rotor_blade_transparency.val = 0.98f;
            //rotor_blade_transparency.min = 0f;
            //rotor_blade_transparency.max = 1f;
            //rotor_blade_transparency.hint = "Rotor blade transparency factor when rotating (1: full transparent)";
            //rotor_blade_transparency.comment = "";
            //rotor_blade_transparency.unit = "(0...1)";
            //rotor_blade_transparency.save_under_player_prefs = true;

        }
    }


    [Serializable]
    public class stru_graphic_quality
    {
        public stru_bool motion_blur { get; set; } // 
        public stru_bool bloom { get; set; } // 
        public stru_bool depthoffield { get; set; } // 
        public stru_list quality_setting { get; set; } // 
        public stru_list resolution_setting { get; set; } // 


        public stru_graphic_quality()
        {
            motion_blur = new stru_bool();
            bloom = new stru_bool();
            depthoffield = new stru_bool();
            quality_setting = new stru_list();
            resolution_setting = new stru_list();


            motion_blur.val = true;
            motion_blur.hint = "Enables or disables motion blur effect.";
            motion_blur.comment = "";
            motion_blur.unit = "-";
            motion_blur.save_under_player_prefs = true;

            bloom.val = true;
            bloom.hint = "Enables or disables bloom effect. (stength see under scenery -> sun_bloom_intensity)";
            bloom.comment = "";
            bloom.unit = "-";
            bloom.save_under_player_prefs = true;

            depthoffield.val = true;
            depthoffield.hint = "Enables or disables depth of field effect.";
            depthoffield.comment = "";
            depthoffield.unit = "-";
            depthoffield.save_under_player_prefs = true;

            quality_setting.val = 2;
            quality_setting.str = new List<string> { "Low", "High", "Very High", "Ultra" }; // 0 1 2 3
            quality_setting.hint = "Sets graphics quality level.";
            quality_setting.comment = "";
            quality_setting.unit = ""; 
            quality_setting.save_under_player_prefs = true;

            resolution_setting.val = 0;
            resolution_setting.str = new List<string>();
            Resolution[] resolutions = Screen.resolutions;
            for (int i = 0; i<resolutions.Length; i++)
            {
                if(resolutions[i].width > 1024)
                    resolution_setting.str.Add(resolutions[i].width + " x " + resolutions[i].height);
                    //if (resolutions[i].width == Screen.width && resolutions[i].height == Screen.height)
                    //    resolution_setting.val = i; // currentResolutionIndex 
            }
            if(resolution_setting.str.Count > 0) // set highest resolution as default
                resolution_setting.val = resolution_setting.str.Count-1;
            resolution_setting.hint = "Change monitor resolution.";
            resolution_setting.comment = "";
            resolution_setting.unit = "";
            resolution_setting.save_under_player_prefs = true;

        }
    }


    [Serializable]
    public class stru_graphic_quality_VR
    {
        
        public stru_bool rotor_disk_complexity_VR { get; set; } // 
        //public stru_bool motion_blur_VR { get; set; } // 
        public stru_bool bloom_VR { get; set; } // 
        //public stru_bool depthoffield_VR { get; set; } // 
        public stru_list quality_setting_VR { get; set; } // 
        public stru_list resolution_setting_VR { get; set; } // 

        public stru_graphic_quality_VR()
        {
            rotor_disk_complexity_VR = new stru_bool();
            //motion_blur_VR = new stru_bool();
            bloom_VR = new stru_bool();
            //depthoffield_VR = new stru_bool();
            quality_setting_VR = new stru_list();
            resolution_setting_VR = new stru_list();


            rotor_disk_complexity_VR.val = false;
            rotor_disk_complexity_VR.hint = "Rotor disk simple (false) oder complex (true) model";
            rotor_disk_complexity_VR.comment = "";
            rotor_disk_complexity_VR.unit = "-";
            rotor_disk_complexity_VR.save_under_player_prefs = true;

            //motion_blur_VR.val = false;
            //motion_blur_VR.hint = "Enables or disables motion blur effect.";
            //motion_blur_VR.comment = "";
            //motion_blur_VR.unit = "-";
            //motion_blur_VR.save_under_player_prefs = true;

            bloom_VR.val = false;
            bloom_VR.hint = "Enables or disables bloom effect. (stength see under scenery -> sun_bloom_intensity)";
            bloom_VR.comment = "";
            bloom_VR.unit = "-";
            bloom_VR.save_under_player_prefs = true;

            //depthoffield_VR.val = true;
            //depthoffield_VR.hint = "Enables or disables depth of field effect.";
            //depthoffield_VR.comment = "";
            //depthoffield_VR.unit = "-";
            //depthoffield_VR.save_under_player_prefs = true;

            quality_setting_VR.val = 1;
            quality_setting_VR.str = new List<string> { "Low", "High", "Very High", "Ultra" }; // 0 1 2 3
            quality_setting_VR.hint = "Sets graphics quality level.";
            quality_setting_VR.comment = "";
            quality_setting_VR.unit = "";
            quality_setting_VR.save_under_player_prefs = true;

            resolution_setting_VR.val = 0;
            resolution_setting_VR.str = new List<string>();
            Resolution[] resolutions = Screen.resolutions;
            for (int i = 0; i < resolutions.Length; i++)
            {
                if (resolutions[i].width > 1024)
                    resolution_setting_VR.str.Add(resolutions[i].width + " x " + resolutions[i].height);
                //if (resolutions[i].width == Screen.width && resolutions[i].height == Screen.height)
                //    resolution_setting.val = i; // currentResolutionIndex 
            }
            resolution_setting_VR.val = 0;// set lowest resolution as default
            resolution_setting_VR.hint = "Change monitor resolution.";
            resolution_setting_VR.comment = "";
            resolution_setting_VR.unit = "";
            resolution_setting_VR.save_under_player_prefs = true;

        }
    }



    [Serializable]
    public class stru_various
    {
        public stru_list sceneries_file_location { get; set; } // []
        public stru_int refreshRate_VR { get; set; } // [-]

        public stru_various()
        {
            sceneries_file_location = new stru_list();
            refreshRate_VR = new stru_int();


            sceneries_file_location.val = 1;
            sceneries_file_location.str = new List<string> { "Streaming assets" ,  "Persistent data" };
            sceneries_file_location.hint = "Where should sceneries be saved. 'Peristent data' (only option on MacOS) is outside of game folder.";
            sceneries_file_location.comment = "If 'Peristent data' is seleceted, downloaded files does not need to be downloaded every time, if game is updated.";
            sceneries_file_location.unit = "";
            sceneries_file_location.save_under_player_prefs = true;



            refreshRate_VR.val = 90;
            refreshRate_VR.min = 25;
            refreshRate_VR.max = 200;
            refreshRate_VR.hint = "VR refreshrate is used, if automatic detection fails";
            refreshRate_VR.comment = "";
            refreshRate_VR.unit = "Hz";
            refreshRate_VR.save_under_player_prefs = true;
            
        }
    }

    [Serializable]
    public class stru_simulation
    {
        public stru_audio audio { get; set; }
        public stru_camera camera { get; set; }
        public stru_gameplay gameplay { get; set; }
        public stru_graphic_settings graphic_settings { get; set; }
        public stru_graphic_quality graphic_quality { get; set; }
        public stru_graphic_quality_VR graphic_quality_VR { get; set; }
        public stru_various various { get; set; }

        public stru_simulation()
        {
            audio = new stru_audio();
            camera = new stru_camera();
            gameplay = new stru_gameplay();
            graphic_settings = new stru_graphic_settings();
            graphic_quality = new stru_graphic_quality();
            graphic_quality_VR = new stru_graphic_quality_VR(); // VR mode
            various = new stru_various();
        }

        public void get_stru_simulation_settings_from_player_prefs() 
        {
            // ##################################################################################
            // Get PlayerPrefs for "simulation"-structure
            // ##################################################################################
            //this.physics.delta_t.val = PlayerPrefs.GetFloat("__simulation_" + "delta_t", this.physics.delta_t.val);

            this.audio.master_sound_volume.val = PlayerPrefs.GetFloat("__simulation_" + "master_sound_volume", this.audio.master_sound_volume.val);
            this.audio.commentator_audio_source_volume.val = PlayerPrefs.GetFloat("__simulation_" + "commentator_audio_source_volume", this.audio.commentator_audio_source_volume.val);
            this.audio.crash_audio_source_volume.val = PlayerPrefs.GetFloat("__simulation_" + "crash_audio_source_volume", this.audio.crash_audio_source_volume.val);
            
            this.camera.stiffness.val = PlayerPrefs.GetFloat("__simulation_" + "stiffness", this.camera.stiffness.val);
            this.camera.auto_zoom.val = (PlayerPrefs.GetInt("__simulation_" + "auto_zoom", this.camera.auto_zoom.val == false ? 0 : 1)) == 0 ? false : true;
            this.camera.fov.val = PlayerPrefs.GetFloat("__simulation_" + "fov", this.camera.fov.val);
            this.camera.shaking.val = PlayerPrefs.GetFloat("__simulation_" + "shaking", this.camera.shaking.val);
            this.camera.xr_zoom_factor.val = PlayerPrefs.GetFloat("__simulation_" + "xr_zoom_factor", this.camera.xr_zoom_factor.val);
            this.camera.keep_ground_visible.val = PlayerPrefs.GetFloat("__simulation_" + "keep_ground_visible", this.camera.keep_ground_visible.val);

            this.gameplay.show_pilot.val = (PlayerPrefs.GetInt("__simulation_" + "show_pilot", this.gameplay.show_pilot.val == false ? 0 : 1)) == 0 ? false : true;
            this.gameplay.show_fps.val = (PlayerPrefs.GetInt("__simulation_" + "show_fps", this.gameplay.show_fps.val == false ? 0 : 1)) == 0 ? false : true;
            this.gameplay.delay_after_reset.val = PlayerPrefs.GetFloat("__simulation_" + "delay_after_reset", this.gameplay.delay_after_reset.val);
            this.gameplay.wheel_brake_on_after_heli_change.val = (PlayerPrefs.GetInt("__simulation_" + "wheel_brake_on_after_heli_change", this.gameplay.wheel_brake_on_after_heli_change.val == false ? 0 : 1)) == 0 ? false : true;
            this.gameplay.limit_mouse_to_game.val = (PlayerPrefs.GetInt("__simulation_" + "limit_mouse_to_game", this.gameplay.limit_mouse_to_game.val == false ? 0 : 1)) == 0 ? false : true;

            this.graphic_settings.rotor_disk_complexity.val = (PlayerPrefs.GetInt("__simulation_" + "rotor_disk_complexity", this.graphic_settings.rotor_disk_complexity.val == false ? 0 : 1)) == 0 ? false : true;
            this.graphic_settings.rotor_disk_transparency.val = PlayerPrefs.GetFloat("__simulation_" + "rotor_disk_transparency", this.graphic_settings.rotor_disk_transparency.val);
            //this.graphic_settings.rotor_blade_transparency.val = PlayerPrefs.GetFloat("__simulation_" + "rotor_blade_transparency", this.graphic_settings.rotor_blade_transparency.val);

            this.graphic_quality.motion_blur.val = (PlayerPrefs.GetInt("__simulation_" + "motion_blur", this.graphic_quality.motion_blur.val == false ? 0 : 1)) == 0 ? false : true;
            this.graphic_quality.bloom.val = (PlayerPrefs.GetInt("__simulation_" + "bloom", this.graphic_quality.bloom.val == false ? 0 : 1)) == 0 ? false : true;
            this.graphic_quality.depthoffield.val = (PlayerPrefs.GetInt("__simulation_" + "depthoffield", this.graphic_quality.depthoffield.val == false ? 0 : 1)) == 0 ? false : true;
            this.graphic_quality.quality_setting.val = (PlayerPrefs.GetInt("__simulation_" + "quality_setting", this.graphic_quality.quality_setting.val));
            this.graphic_quality.resolution_setting.val = (PlayerPrefs.GetInt("__simulation_" + "resolution_setting", this.graphic_quality.resolution_setting.val));

            this.graphic_quality_VR.rotor_disk_complexity_VR.val = (PlayerPrefs.GetInt("__simulation_" + "rotor_disk_complexity_VR", this.graphic_quality_VR.rotor_disk_complexity_VR.val == false ? 0 : 1)) == 0 ? false : true;
            //this.graphic_quality_VR.motion_blur_VR.val = (PlayerPrefs.GetInt("__simulation_" + "motion_blur_VR", this.graphic_quality_VR.motion_blur_VR.val == false ? 0 : 1)) == 0 ? false : true;
            this.graphic_quality_VR.bloom_VR.val = (PlayerPrefs.GetInt("__simulation_" + "bloom_VR", this.graphic_quality_VR.bloom_VR.val == false ? 0 : 1)) == 0 ? false : true;
            //this.graphic_quality_VR.depthoffield_VR.val = (PlayerPrefs.GetInt("__simulation_" + "depthoffield_VR", this.graphic_quality_VR.depthoffield_VR.val == false ? 0 : 1)) == 0 ? false : true;
            this.graphic_quality_VR.quality_setting_VR.val = (PlayerPrefs.GetInt("__simulation_" + "quality_setting_VR", this.graphic_quality_VR.quality_setting_VR.val));
            this.graphic_quality_VR.resolution_setting_VR.val = (PlayerPrefs.GetInt("__simulation_" + "resolution_setting_VR", this.graphic_quality_VR.resolution_setting_VR.val));


            this.various.sceneries_file_location.val = (PlayerPrefs.GetInt("__simulation_" + "sceneries_file_location", this.various.sceneries_file_location.val));
            this.various.refreshRate_VR.val = (PlayerPrefs.GetInt("__simulation_" + "refreshRate_VR", this.various.refreshRate_VR.val));

 
        // ##################################################################################
    }

    }
    // ##################################################################################



    // ##################################################################################
    // scenery parameter
    // ##################################################################################
    [Serializable]
    public class stru_scenery
    {
        /// <summary> Paths (e.g. "scenery/gravity") of the physics parameters pinned to the in-sim overlay. The pins of the scenery and of the simulation tab live here. Always written. </summary>
        public List<string> pinned_parameters { get; set; }
        public stru_float camera_height { get; set; } // [m] 
        public stru_float ambient_sound_volume { get; set; } // [0...1] 
        public stru_initial_position initial_position { get; set; } // [m m m deg deg deg] 
        public stru_animals animals { get; set; } //  
        public stru_lighting lighting { get; set; } // 
        public stru_skybox skybox { get; set; } // 
        public stru_xr xr { get; set; } // 

        public stru_scenery()
        {
            pinned_parameters = new List<string>();
            camera_height = new stru_float();
            ambient_sound_volume = new stru_float();
            initial_position = new stru_initial_position();
            animals = new stru_animals();
            lighting = new stru_lighting();
            skybox = new stru_skybox();
            xr = new stru_xr(); 


            camera_height.val = 1.4f; // [m]
            camera_height.max = 0.00f;
            camera_height.min = 3.0f;
            camera_height.hint = "Camera height";
            camera_height.comment = "";
            camera_height.unit = "m";

            ambient_sound_volume.val = 50.00f;
            ambient_sound_volume.min = 0.000f;
            ambient_sound_volume.max = 100.0f;
            ambient_sound_volume.hint = "Ambient sound volume";
            ambient_sound_volume.comment = "";
            ambient_sound_volume.unit = "%";
        }
    }
    // ##################################################################################



    // ##################################################################################
    // animals parameter
    // ##################################################################################
    [Serializable]
    public class stru_animals
    {
        public stru_int number_of_bird_flocks { get; set; } // [-] 
        public stru_int number_of_insect_flocks { get; set; } // [-] 
        public stru_bird_flock bird_flock { get; set; }          
        public stru_insect_flock insect_flock { get; set; }

        public stru_animals()
        {
            number_of_bird_flocks = new stru_int();
            number_of_insect_flocks = new stru_int();
            bird_flock = new stru_bird_flock();
            insect_flock = new stru_insect_flock();

            number_of_bird_flocks.val = 1;
            number_of_bird_flocks.max = 0;
            number_of_bird_flocks.min = 5;
            number_of_bird_flocks.hint = "Number of bird flocks";
            number_of_bird_flocks.comment = "";
            number_of_bird_flocks.unit = "-";

            number_of_insect_flocks.val = 1;
            number_of_insect_flocks.max = 0;
            number_of_insect_flocks.min = 5;
            number_of_insect_flocks.hint = "Number of insects flocks";
            number_of_insect_flocks.comment = "";
            number_of_insect_flocks.unit = "-";
        }
    }
    // ##################################################################################



    // ##################################################################################
    // animal flock parameter
    // ##################################################################################
    [Serializable]
    public class stru_flock
    {
        public stru_int number_of_animals { get; set; } // [-] 
        public stru_float area_size { get; set; } // [m] 
        public stru_float area_height_min { get; set; } // [m]
        public stru_float area_height_max { get; set; } // [m]
        public stru_float animal_scale_variation { get; set; } // [%]
        public stru_float animal_animation_speed { get; set; } // [%]
        public stru_float animal_speed_min { get; set; } // [m/sec]
        public stru_float animal_speed_max { get; set; } // [m/sec]
        public stru_float animal_rotation_speed { get; set; } // [?]
        public stru_float animal_neighbour_distance { get; set; } // [m]
        public stru_float target_update_value { get; set; } // [-]
        public stru_float apply_rules_value { get; set; } // [-]
        public stru_float avoid_animal_distance { get; set; } // [m]
        public stru_float avoid_helicopter_distance { get; set; } // [m]       
        public stru_bool show_flock_target { get; set; } // [-]

        public stru_flock()
        {
            number_of_animals = new stru_int();
            area_size = new stru_float();
            area_height_min = new stru_float();
            area_height_max = new stru_float();
            animal_scale_variation = new stru_float();
            animal_animation_speed = new stru_float();
            animal_speed_min = new stru_float();
            animal_speed_max = new stru_float();
            animal_rotation_speed = new stru_float();
            animal_neighbour_distance = new stru_float();
            target_update_value = new stru_float();
            apply_rules_value = new stru_float();
            avoid_animal_distance = new stru_float();
            avoid_helicopter_distance = new stru_float();  
            show_flock_target = new stru_bool();
        }
    }


    // ##################################################################################
    // animal flock parameter
    // ##################################################################################
    [Serializable]
    public class stru_bird_flock : stru_flock
    {
        public stru_bird_flock()
        {
            number_of_animals.val = 10;
            number_of_animals.min = 0;
            number_of_animals.max = 50;
            number_of_animals.hint = "Number of birds";
            number_of_animals.comment = "";
            number_of_animals.unit = "-";

            area_size.val = 300;
            area_size.min = 50;
            area_size.max = 1000;
            area_size.hint = "Squared area length/2 for birds to fly in";
            area_size.comment = "";
            area_size.unit = "m";

            area_height_min.val = 25;
            area_height_min.min = 0;
            area_height_min.max = 500;
            area_height_min.hint = "Minimum flight height of birds";
            area_height_min.comment = "";
            area_height_min.unit = "m";

            area_height_max.val = 55;
            area_height_max.min = 0;
            area_height_max.max = 500;
            area_height_max.hint = "Maximum flight height of birds";
            area_height_max.comment = "";
            area_height_max.unit = "m";

            animal_scale_variation.val = 25f;
            animal_scale_variation.min = 0;
            animal_scale_variation.max = 500;
            animal_scale_variation.hint = "Variation in size of birds";
            animal_scale_variation.comment = "";
            animal_scale_variation.unit = "%";

            animal_animation_speed.val = 200f;
            animal_animation_speed.min = 0;
            animal_animation_speed.max = 10000;
            animal_animation_speed.hint = "Animation speed factor";
            animal_animation_speed.comment = "";
            animal_animation_speed.unit = "%";

            animal_speed_min.val = 3;
            animal_speed_min.min = 0;
            animal_speed_min.max = 1;
            animal_speed_min.hint = "Minimum flight speed of birds";
            animal_speed_min.comment = "";
            animal_speed_min.unit = "m/sec";

            animal_speed_max.val = 20;
            animal_speed_max.min = 0;
            animal_speed_max.max = 40;
            animal_speed_max.hint = "Maximum flight speed of birds";
            animal_speed_max.comment = "";
            animal_speed_max.unit = "m/sec";

            animal_rotation_speed.val = 0.5f;
            animal_rotation_speed.min = 0.1f;
            animal_rotation_speed.max = 10;
            animal_rotation_speed.hint = "Maximum turning speed of birds";
            animal_rotation_speed.comment = "";
            animal_rotation_speed.unit = "rad/sec?";

            animal_neighbour_distance.val = 75;
            animal_neighbour_distance.min = 0.1f;
            animal_neighbour_distance.max = 500;
            animal_neighbour_distance.hint = "Distance between two birds below where they start to build flocks";
            animal_neighbour_distance.comment = "";
            animal_neighbour_distance.unit = "m";

            target_update_value.val = 20;
            target_update_value.min = 0.1f;
            target_update_value.max = 50;
            target_update_value.hint = "How often the target is updated";
            target_update_value.comment = "";
            target_update_value.unit = "-";

            apply_rules_value.val = 7;
            apply_rules_value.min = 0.1f;
            apply_rules_value.max = 20;
            apply_rules_value.hint = "How often the flocking algorithm should be updated for each bird";
            apply_rules_value.comment = "";
            apply_rules_value.unit = "-";

            avoid_animal_distance.val = 25;
            avoid_animal_distance.min = 0.1f;
            avoid_animal_distance.max = 20;
            avoid_animal_distance.hint = "Distance under where birds try to avoid collision each other";
            avoid_animal_distance.comment = "";
            avoid_animal_distance.unit = "m";

            avoid_helicopter_distance.val = 30;
            avoid_helicopter_distance.min = 10;
            avoid_helicopter_distance.max = 200;
            avoid_helicopter_distance.hint = "Distance under where birds try to avoid collision with the helicopter";
            avoid_helicopter_distance.comment = "";
            avoid_helicopter_distance.unit = "m";

            show_flock_target.val = false;
            show_flock_target.hint = "Show flock target as white sphere";
            show_flock_target.comment = "";
            show_flock_target.unit = "-";
    
        }
    }
    // ##################################################################################



    // ##################################################################################
    // animal flock parameter
    // ##################################################################################
    [Serializable]
    public class stru_insect_flock : stru_flock
    {
        public stru_insect_flock()
        {
            number_of_animals.val = 40;
            number_of_animals.min = 0;
            number_of_animals.max = 200;
            number_of_animals.hint = "Number of insects";
            number_of_animals.comment = "";
            number_of_animals.unit = "-";

            area_size.val = 2.5f;
            area_size.min = 1;
            area_size.max = 1000;
            area_size.hint = "Squared area length/2 for insects to fly in";
            area_size.comment = "";
            area_size.unit = "m";

            area_height_min.val = 1.25f;
            area_height_min.min = 0;
            area_height_min.max = 2;
            area_height_min.hint = "Minimum flight height of insects";
            area_height_min.comment = "";
            area_height_min.unit = "m";

            area_height_max.val = 2.5f;
            area_height_max.min = 0;
            area_height_max.max = 10;
            area_height_max.hint = "Maximum flight height of insects";
            area_height_max.comment = "";
            area_height_max.unit = "m";

            animal_scale_variation.val = 25;
            animal_scale_variation.min = 0;
            animal_scale_variation.max = 500;
            animal_scale_variation.hint = "Variation in size of insects";
            animal_scale_variation.comment = "Variation in size of insects";
            animal_scale_variation.unit = "%";

            animal_animation_speed.val = 1000;
            animal_animation_speed.min = 0;
            animal_animation_speed.max = 10000;
            animal_animation_speed.hint = "Animation speed factor";
            animal_animation_speed.comment = "";
            animal_animation_speed.unit = "%";

            animal_speed_min.val = 0.3f;
            animal_speed_min.min = 0;
            animal_speed_min.max = 1;
            animal_speed_min.hint = "Minimum flight speed of insects";
            animal_speed_min.comment = "";
            animal_speed_min.unit = "m/sec";

            animal_speed_max.val = 0.6f;
            animal_speed_max.min = 0;
            animal_speed_max.max = 4;
            animal_speed_max.hint = "Maximum flight speed of insects";
            animal_speed_max.comment = "";
            animal_speed_max.unit = "m/sec";

            animal_rotation_speed.val = 1.0f;
            animal_rotation_speed.min = 0.1f;
            animal_rotation_speed.max = 5;
            animal_rotation_speed.hint = "Maximum turning speed of insects";
            animal_rotation_speed.comment = "";
            animal_rotation_speed.unit = "rad/sec?";

            animal_neighbour_distance.val = 0.6f;
            animal_neighbour_distance.min = 0.1f;
            animal_neighbour_distance.max = 5;
            animal_neighbour_distance.hint = "Distance between two insects below where they start to build flocks";
            animal_neighbour_distance.comment = "";
            animal_neighbour_distance.unit = "m";

            target_update_value.val = 20;
            target_update_value.min = 0.1f;
            target_update_value.max = 50;
            target_update_value.hint = "How often the target is updated";
            target_update_value.comment = "";
            target_update_value.unit = "-";

            apply_rules_value.val = 10;
            apply_rules_value.min = 0.1f;
            apply_rules_value.max = 20;
            apply_rules_value.hint = "How often the flocking algorithm should be updated for each insect";
            apply_rules_value.comment = "";
            apply_rules_value.unit = "-";

            avoid_animal_distance.val = 0.4f;
            avoid_animal_distance.min = 0.1f;
            avoid_animal_distance.max = 10;
            avoid_animal_distance.hint = "Distance under where insects try to avoid collision each other";
            avoid_animal_distance.comment = "";
            avoid_animal_distance.unit = "m";

            avoid_helicopter_distance.val = 4;
            avoid_helicopter_distance.min = 1;
            avoid_helicopter_distance.max = 200;
            avoid_helicopter_distance.hint = "Distance under where insects try to avoid collision with the helicopter";
            avoid_helicopter_distance.comment = "";
            avoid_helicopter_distance.unit = "m";

            show_flock_target.val = false;
            show_flock_target.hint = "Show flock target as white sphere";
            show_flock_target.comment = "";
            show_flock_target.unit = "-";
        }
    }
    // ##################################################################################



    // ##################################################################################
    // environment lighting parameter
    // ##################################################################################
    [Serializable]
    public class stru_lighting
    {
        public stru_Vector3 sun_position { get; set; } // [m] 
        public stru_float sun_intensity { get; set; } // [-] 
        public stru_float sun_shadow_strength { get; set; } // [-] 
        public stru_float sun_bloom_intensity { get; set; } // [-] 
        public stru_float sun_bloom_blinded_by_sun_intensity { get; set; } // [] 
        public stru_Vector3 ambient_light_color { get; set; } // [0...1, 0...1, 0...1] 
        public stru_float ambient_light_intensity { get; set; }// [0...1] 

        public stru_lighting()
        {
            sun_position = new stru_Vector3();
            sun_intensity = new stru_float();
            sun_shadow_strength = new stru_float();
            sun_bloom_intensity = new stru_float();
            sun_bloom_blinded_by_sun_intensity = new stru_float();
            ambient_light_color = new stru_Vector3();
            ambient_light_intensity = new stru_float();


            sun_position.vect3 = new Vector3 { x = 10.55f, y = 9.64f, z = 0.48f }; // [m]
            sun_position.hint = "Sun position";
            sun_position.comment = "";
            sun_position.unit = "m";

            sun_intensity.val = 3.0f;
            sun_intensity.max = 0.00f;
            sun_intensity.min = 10.0f;
            sun_intensity.hint = "Sun intensity";
            sun_intensity.comment = "";
            sun_intensity.unit = "-";

            sun_shadow_strength.val = 0.4f;
            sun_shadow_strength.max = 0f;
            sun_shadow_strength.min = 1f;
            sun_shadow_strength.hint = "Shadow strength";
            sun_shadow_strength.comment = "";
            sun_shadow_strength.unit = "0...1";

            sun_bloom_intensity.val = 1.2f;
            sun_bloom_intensity.max = 0f;
            sun_bloom_intensity.min = 10f;
            sun_bloom_intensity.hint = "Sun bloom effect intensity";
            sun_bloom_intensity.comment = "";
            sun_bloom_intensity.unit = " ";

            sun_bloom_blinded_by_sun_intensity.val = 18.0f;
            sun_bloom_blinded_by_sun_intensity.max = 0f;
            sun_bloom_blinded_by_sun_intensity.min = 30f;
            sun_bloom_blinded_by_sun_intensity.hint = "Sun bloom effect intensity while blinded by sun";
            sun_bloom_blinded_by_sun_intensity.comment = "";
            sun_bloom_blinded_by_sun_intensity.unit = " ";

            ambient_light_color.vect3 = new Vector3 { x = 191.0f / 255.0f, y = 191.0f / 255.0f, z = 191.0f / 255.0f }; // []
            ambient_light_color.hint = "Ambient light color";
            ambient_light_color.comment = "";
            ambient_light_color.unit = "rgb";

            ambient_light_intensity.val = 1.0f; // []
            ambient_light_intensity.max = 0.00f;
            ambient_light_intensity.min = 10.0f;
            ambient_light_intensity.hint = "Ambient light intensity";
            ambient_light_intensity.comment = "";
            ambient_light_intensity.unit = "-";

        }
    }
    // ##################################################################################



    // ##################################################################################
    // skybox parameter
    // ##################################################################################
    [Serializable]
    public class stru_skybox
    {
        public stru_Vector3 skybox_tint_color { get; set; } // [0...1, 0...1, 0...1] 
        public stru_float skybox_exposure { get; set; } // [] 
        public stru_bool skybox_flipping_horizontally { get; set; } // [bool] 
        public stru_float skybox_rotation { get; set; } // [deg] 
      
        public stru_skybox()
        {
            skybox_tint_color = new stru_Vector3();
            skybox_exposure = new stru_float();
            skybox_flipping_horizontally = new stru_bool();
            skybox_rotation = new stru_float();


            skybox_tint_color.vect3 = new Vector3 { x = 1, y = 1, z = 1 };
            skybox_tint_color.hint = "Tint color";
            skybox_tint_color.comment = "";
            skybox_tint_color.unit = "rgb";

            skybox_exposure.val = 0.5f;
            skybox_exposure.max = 0.00f;
            skybox_exposure.min = 2.0f;
            skybox_exposure.hint = "Exposure";
            skybox_exposure.comment = "";
            skybox_exposure.unit = "-";

            skybox_flipping_horizontally.val = true;
            skybox_flipping_horizontally.hint = "Flipping horizontally";
            skybox_flipping_horizontally.comment = "";
            skybox_flipping_horizontally.unit = "-";

            skybox_rotation.val = 0;
            skybox_rotation.max = 0.00f;
            skybox_rotation.min = 360f;
            skybox_rotation.hint = "Rotate horizontally";
            skybox_rotation.comment = "";
            skybox_rotation.unit = "-";
        }
    }
    // ##################################################################################



    // ##################################################################################
    // virtual reality parameter
    // ##################################################################################
    [Serializable]
    public class stru_xr
    {
        public stru_Vector3 canvas_position { get; set; } // [m m m] 
        public stru_Vector3 canvas_rotation { get; set; } // [deg deg deg] 

        public stru_xr()
        {
            canvas_position = new stru_Vector3();
            canvas_rotation = new stru_Vector3();

            canvas_position.vect3 = new Vector3 { x = 0.0f, y = 3.2f, z = 7.0f }; 
            canvas_position.hint = "Canvas position";
            canvas_position.comment = "";
            canvas_position.unit = "m";

            canvas_rotation.vect3 = new Vector3 { x = 0, y = 0, z = 0 };
            canvas_rotation.hint = "Canvas rotation";
            canvas_rotation.comment = "";
            canvas_rotation.unit = "deg";
        }
    }
    // ##################################################################################



    // ##################################################################################
    // parameter for helicopter's initial postion in scenery 
    // ##################################################################################
    [Serializable]
    public class stru_initial_position
    {
        public stru_Vector3 position { get; set; } // [m] heli initial position in unity's left handed system
        public stru_Vector3 orientation { get; set; } // [deg] heli initial orientation in unity's left handed system

        public stru_initial_position()
        {
            position = new stru_Vector3();
            orientation = new stru_Vector3();

            position.vect3 = new Vector3 { x = 0.0f, y = 0.00f, z = 5.0f };
            position.hint = "Initial position in unity's left handed system.";
            position.comment = "";
            position.unit = "m";

            orientation.vect3 = new Vector3 { x = 0.0f, y = 30.0f, z = 0.0f };
            orientation.hint = "Initial orientation, left handed, intrinsic rotation z-x-y (S312 or B213)";
            orientation.comment = "";
            orientation.unit = "deg";
        }
    }
    // ##################################################################################
   


    // ##################################################################################
    // rotor blur parameter (RotorBlurController on "<Rotor>_Blur"), one set per rotor
    // the blurred look is reached at rpm_fade_end; at and below rpm_fade_start the blur uses the initial_* values
    // ##################################################################################
    [Serializable]
    public class stru_rotor_blur
    {
        public stru_float blade_transparency { get; set; } // [0...1]
        public stru_float blade_spread_deg { get; set; } // [deg]
        public stru_float blade_spreading { get; set; } // [deg]
        public stru_float blade_sigma { get; set; } // [-]
        public stru_Vector3 blade_color { get; set; } // [0...1] RGB
        public stru_float hub_transparency { get; set; } // [0...1]
        public stru_float hub_spread_deg { get; set; } // [deg]
        public stru_float hub_spreading { get; set; } // [deg]
        public stru_float hub_sigma { get; set; } // [-]
        public stru_Vector3 hub_color { get; set; } // [0...1] RGB
        public stru_float rpm_fade_start { get; set; } // [rpm]
        public stru_float rpm_fade_end { get; set; } // [rpm]
        public stru_float low_rpm_geometry_threshold { get; set; } // [rpm]
        public stru_float initial_blade_transparency { get; set; } // [0...1]
        public stru_float initial_blade_spread_deg { get; set; } // [deg]
        public stru_float initial_blade_spreading { get; set; } // [deg]
        public stru_float initial_blade_sigma { get; set; } // [-]
        public stru_float initial_hub_transparency { get; set; } // [0...1]
        public stru_float initial_hub_spread_deg { get; set; } // [deg]
        public stru_float initial_hub_spreading { get; set; } // [deg]
        public stru_float initial_hub_sigma { get; set; } // [-]
        public stru_Vector3 blade_spec_color { get; set; } // [0...1] RGB
        public stru_float blade_spec_intensity { get; set; } // [-]
        public stru_float blade_spec_sharpness { get; set; } // [-]
        public stru_float blade_spec_threshold { get; set; } // [-]
        public stru_float blade_smoothness { get; set; } // [-]
        public stru_float blade_diffuse_strength { get; set; } // [-]
        public stru_float blade_ambient_strength { get; set; } // [-]
        public stru_float blade_env_reflection_intensity { get; set; } // [-]
        public stru_float hub_metallic { get; set; } // [0...1]
        public stru_float hub_smoothness { get; set; } // [0...1]
        public stru_bool hub_specular_highlights { get; set; } // [-]
        public stru_bool hub_environment_reflections { get; set; } // [-]
        public stru_bool automatic_spreading { get; set; } // [-]

        // defaults: Logo600SE_V3 main rotor (= the template Resources/HelicopterPack/Rotor_Blur)
        public stru_rotor_blur()
        {
            blade_transparency = new stru_float { val = 0.973f, min = 0.0f, max = 1.0f, hint = "Rotor blur: transparency of the blurred blades", comment = "", unit = "-" };
            blade_spread_deg = new stru_float { val = 178f, min = 0.0f, max = 360f, hint = "Rotor blur: angle the blade copies are spread over", comment = "", unit = "deg" };
            blade_spreading = new stru_float { val = 23f, min = 0.0f, max = 360f, hint = "Rotor blur: angular blur of the blades", comment = "", unit = "deg" };
            blade_sigma = new stru_float { val = 0.245f, min = 0.01f, max = 2.0f, hint = "Rotor blur: shape (sigma) of the blade blur", comment = "", unit = "-" };
            blade_color = new stru_Vector3 { vect3 = new Vector3(0.8679245f, 0.8679245f, 0.8679245f), hint = "Rotor blur: color of the blurred blades (RGB 0...1)", comment = "", unit = "-" };
            hub_transparency = new stru_float { val = 0.96f, min = 0.0f, max = 1.0f, hint = "Rotor blur: transparency of the blurred hub", comment = "", unit = "-" };
            hub_spread_deg = new stru_float { val = 174f, min = 0.0f, max = 360f, hint = "Rotor blur: angle the hub copies are spread over", comment = "", unit = "deg" };
            hub_spreading = new stru_float { val = 31f, min = 0.0f, max = 360f, hint = "Rotor blur: angular blur of the hub", comment = "", unit = "deg" };
            hub_sigma = new stru_float { val = 0.385f, min = 0.01f, max = 2.0f, hint = "Rotor blur: shape (sigma) of the hub blur", comment = "", unit = "-" };
            hub_color = new stru_Vector3 { vect3 = new Vector3(0.38993704f, 0.38993704f, 0.38993704f), hint = "Rotor blur: color of the blurred hub (RGB 0...1)", comment = "", unit = "-" };
            rpm_fade_start = new stru_float { val = 150f, min = 0.0f, max = 20000f, hint = "Rotor blur: rotor speed where the blur starts to fade in", comment = "", unit = "rpm" };
            rpm_fade_end = new stru_float { val = 500f, min = 0.0f, max = 20000f, hint = "Rotor blur: rotor speed where the blur is complete", comment = "", unit = "rpm" };
            low_rpm_geometry_threshold = new stru_float { val = 50f, min = 0.0f, max = 20000f, hint = "Rotor blur: below this rotor speed the blades are shown without blur", comment = "", unit = "rpm" };
            initial_blade_transparency = new stru_float { val = 0.95f, min = 0.0f, max = 1.0f, hint = "Rotor blur: transparency of the blurred blades at and below rpm_fade_start", comment = "", unit = "-" };
            initial_blade_spread_deg = new stru_float { val = 30f, min = 0.0f, max = 360f, hint = "Rotor blur: spread angle of the blade copies at and below rpm_fade_start", comment = "", unit = "deg" };
            initial_blade_spreading = new stru_float { val = 30f, min = 0.0f, max = 360f, hint = "Rotor blur: angular blur of the blades at and below rpm_fade_start", comment = "", unit = "deg" };
            initial_blade_sigma = new stru_float { val = 0.35f, min = 0.01f, max = 2.0f, hint = "Rotor blur: shape (sigma) of the blade blur at and below rpm_fade_start", comment = "", unit = "-" };
            initial_hub_transparency = new stru_float { val = 0.95f, min = 0.0f, max = 1.0f, hint = "Rotor blur: transparency of the blurred hub at and below rpm_fade_start", comment = "", unit = "-" };
            initial_hub_spread_deg = new stru_float { val = 30f, min = 0.0f, max = 360f, hint = "Rotor blur: spread angle of the hub copies at and below rpm_fade_start", comment = "", unit = "deg" };
            initial_hub_spreading = new stru_float { val = 30f, min = 0.0f, max = 360f, hint = "Rotor blur: angular blur of the hub at and below rpm_fade_start", comment = "", unit = "deg" };
            initial_hub_sigma = new stru_float { val = 0.35f, min = 0.01f, max = 2.0f, hint = "Rotor blur: shape (sigma) of the hub blur at and below rpm_fade_start", comment = "", unit = "-" };
            blade_spec_color = new stru_Vector3 { vect3 = new Vector3(0.1254902f, 0.1254902f, 0.1254902f), hint = "Rotor blur: specular color of the blurred blades (RGB 0...1)", comment = "", unit = "-" };
            blade_spec_intensity = new stru_float { val = 2500f, min = 0.0f, max = 5000f, hint = "Rotor blur: specular intensity of the blurred blades", comment = "", unit = "-" };
            blade_spec_sharpness = new stru_float { val = 25000f, min = 1.0f, max = 100000f, hint = "Rotor blur: specular sharpness of the blurred blades", comment = "", unit = "-" };
            blade_spec_threshold = new stru_float { val = 50f, min = 0.0f, max = 100f, hint = "Rotor blur: specular threshold of the blurred blades", comment = "", unit = "-" };
            blade_smoothness = new stru_float { val = 1.0f, min = 0.05f, max = 2.0f, hint = "Rotor blur: smoothness of the blurred blades", comment = "", unit = "-" };
            blade_diffuse_strength = new stru_float { val = 3f, min = 0.0f, max = 10f, hint = "Rotor blur: diffuse light strength of the blurred blades", comment = "", unit = "-" };
            blade_ambient_strength = new stru_float { val = 0.4f, min = 0.0f, max = 1.0f, hint = "Rotor blur: ambient light strength of the blurred blades", comment = "", unit = "-" };
            blade_env_reflection_intensity = new stru_float { val = 0.0f, min = 0.0f, max = 0.1f, hint = "Rotor blur: environment reflection intensity of the blurred blades", comment = "", unit = "-" };
            hub_metallic = new stru_float { val = 1.0f, min = 0.0f, max = 1.0f, hint = "Rotor blur: metallic of the blurred hub", comment = "", unit = "-" };
            hub_smoothness = new stru_float { val = 0.5f, min = 0.0f, max = 1.0f, hint = "Rotor blur: smoothness of the blurred hub", comment = "", unit = "-" };
            hub_specular_highlights = new stru_bool { val = true, hint = "Rotor blur: specular highlights on the blurred hub", comment = "", unit = "-" };
            hub_environment_reflections = new stru_bool { val = true, hint = "Rotor blur: environment reflections on the blurred hub", comment = "", unit = "-" };
            automatic_spreading = new stru_bool { val = false, hint = "Rotor blur: compute the angular blur from rpm and frame time instead of blade_spreading/hub_spreading", comment = "", unit = "-" };
        }
    }
    // ##################################################################################



    // ##################################################################################
    // 3D sound of the audio sources of a helicopter pack ("Audio Source <Role>"), one set per role. Only used in pack mode (the scene
    // helicopters keep their inspector values); pitch and volume are set by the scripts every frame.
    // ##################################################################################
    [Serializable]
    public class stru_audio_source
    {
        public stru_float min_distance { get; set; } // [m]
        public stru_float max_distance { get; set; } // [m]
        public stru_float spatial_blend { get; set; } // [0...1]
        public stru_float spread { get; set; } // [deg]

        public stru_audio_source() : this(2f, 60f) { }

        public stru_audio_source(float min_distance_m, float max_distance_m)
        {
            min_distance = new stru_float { val = min_distance_m, min = 0.01f, max = 1000f, hint = "Sound: distance up to which the volume does not decrease", comment = "", unit = "m" };
            max_distance = new stru_float { val = max_distance_m, min = 0.1f, max = 5000f, hint = "Sound: distance where the volume stops decreasing", comment = "", unit = "m" };
            spatial_blend = new stru_float { val = 1f, min = 0.0f, max = 1.0f, hint = "Sound: 0 = 2D (same everywhere), 1 = 3D (position and distance)", comment = "", unit = "-" };
            spread = new stru_float { val = 0f, min = 0.0f, max = 360f, hint = "Sound: spread angle of a 3D sound in the speakers", comment = "", unit = "deg" };
        }
    }

    // defaults: Logo600SE_V3 (Main.unity)
    [Serializable]
    public class stru_audio_sources
    {
        public stru_audio_source motor { get; set; }
        public stru_audio_source mainrotor { get; set; }
        public stru_audio_source tailrotor { get; set; }
        public stru_audio_source propeller { get; set; }
        public stru_audio_source servo { get; set; }

        public stru_audio_sources()
        {
            motor = new stru_audio_source(2f, 60f);
            mainrotor = new stru_audio_source(8f, 100f);
            tailrotor = new stru_audio_source(5f, 150f);
            propeller = new stru_audio_source(5f, 150f);
            servo = new stru_audio_source(0.15f, 4f);
        }
    }
    // ##################################################################################



    // ##################################################################################
    // initial conditions parameter
    // ##################################################################################
    [Serializable]
    public class stru_visual_effects
    {
        public stru_float mainrotor_idle_deformation { get; set; } // [rad] 
        public stru_float mainrotor_running_deformation { get; set; } // [rad] 
        public stru_float tailrotor_idle_deformation { get; set; } // [deg] 
        public stru_float tailrotor_running_deformation { get; set; } // [deg/N] 
        public stru_float propeller_idle_deformation { get; set; } // [deg] 
        public stru_float propeller_running_deformation { get; set; } // [deg/N] 
        public stru_rotor_blur mainrotor_blur { get; set; }
        public stru_rotor_blur tailrotor_blur { get; set; }
        public stru_rotor_blur propeller_blur { get; set; }
        public stru_float landing_gear_or_skids_deflection_stiffness { get; set; } // [-] 
        public stru_float debug_force_arrow_scale { get; set; } // [m/N] 
        public stru_float debug_torque_arrow_scale { get; set; } // [m/N] 

        public stru_visual_effects()
        {
            mainrotor_idle_deformation = new stru_float();
            mainrotor_running_deformation = new stru_float();
            tailrotor_idle_deformation = new stru_float();
            tailrotor_running_deformation = new stru_float();
            propeller_idle_deformation = new stru_float();
            propeller_running_deformation = new stru_float();
            mainrotor_blur = new stru_rotor_blur();
            tailrotor_blur = new stru_rotor_blur();
            propeller_blur = new stru_rotor_blur();
            landing_gear_or_skids_deflection_stiffness = new stru_float();
            debug_force_arrow_scale = new stru_float();
            debug_torque_arrow_scale = new stru_float();

            mainrotor_idle_deformation.val = 2.0f;
            mainrotor_idle_deformation.max = 10.0f;
            mainrotor_idle_deformation.min = 0.00f;
            mainrotor_idle_deformation.hint = "Mainrotor deformation during ideling due to gravity.";
            mainrotor_idle_deformation.comment = "";
            mainrotor_idle_deformation.unit = "deg";

            mainrotor_running_deformation.val = 0.02f;
            mainrotor_running_deformation.max = 10.0f;
            mainrotor_running_deformation.min = 0.00f;
            mainrotor_running_deformation.hint = "Mainrotor deformation due to lifting force.";
            mainrotor_running_deformation.comment = "";
            mainrotor_running_deformation.unit = "deg/N";

            // 0: no deformation. Gravity cones a rotor only if its shaft is vertical (tail rotor of a tandem helicopter)
            tailrotor_idle_deformation.val = 0.0f;
            tailrotor_idle_deformation.max = 10.0f;
            tailrotor_idle_deformation.min = 0.00f;
            tailrotor_idle_deformation.hint = "Tailrotor deformation during ideling due to gravity (vertical shaft, i.e. tandem).";
            tailrotor_idle_deformation.comment = "";
            tailrotor_idle_deformation.unit = "deg";

            tailrotor_running_deformation.val = 0.0f;
            tailrotor_running_deformation.max = 10.0f;
            tailrotor_running_deformation.min = 0.00f;
            tailrotor_running_deformation.hint = "Tailrotor deformation due to thrust.";
            tailrotor_running_deformation.comment = "";
            tailrotor_running_deformation.unit = "deg/N";

            propeller_idle_deformation.val = 0.0f;
            propeller_idle_deformation.max = 10.0f;
            propeller_idle_deformation.min = 0.00f;
            propeller_idle_deformation.hint = "Propeller deformation during ideling due to gravity (vertical shaft).";
            propeller_idle_deformation.comment = "";
            propeller_idle_deformation.unit = "deg";

            propeller_running_deformation.val = 0.0f;
            propeller_running_deformation.max = 10.0f;
            propeller_running_deformation.min = 0.00f;
            propeller_running_deformation.hint = "Propeller deformation due to thrust.";
            propeller_running_deformation.comment = "";
            propeller_running_deformation.unit = "deg/N";

            // Logo600SE_V3 tail rotor
            tailrotor_blur.blade_transparency.val = 0.992f;
            tailrotor_blur.hub_color.vect3 = new Vector3(0.39215687f, 0.39215687f, 0.39215687f);


            landing_gear_or_skids_deflection_stiffness.val = 100f;
            landing_gear_or_skids_deflection_stiffness.max = 0.00f;
            landing_gear_or_skids_deflection_stiffness.min = 100000.0f;
            landing_gear_or_skids_deflection_stiffness.hint = "Normalized stiffness parameter for deformation of landing gear or skids.";
            landing_gear_or_skids_deflection_stiffness.comment = "";
            landing_gear_or_skids_deflection_stiffness.unit = "-";



            debug_force_arrow_scale.val = 0.05f;
            debug_force_arrow_scale.max = 100f;
            debug_force_arrow_scale.min = 0.001f;
            debug_force_arrow_scale.hint = "Size of the force arrows if debugging is enabled (key d x2).";
            debug_force_arrow_scale.comment = "";
            debug_force_arrow_scale.unit = "N/m";

            debug_torque_arrow_scale.val = 0.50f;
            debug_torque_arrow_scale.max = 100f;
            debug_torque_arrow_scale.min = 0.001f;
            debug_torque_arrow_scale.hint = "Size of the toruqe arrows if debugging is enabled (key d x2).";
            debug_torque_arrow_scale.comment = "";
            debug_torque_arrow_scale.unit = "N/m";

          
        }
    }
    // ##################################################################################

    

    // ##################################################################################
    // stick parameter
    // ##################################################################################
    [Serializable]
    public class stru_stick
    {
        public stru_Vector3 clearance { get; set; } // [0...1] 
        public stru_Vector3 expo { get; set; } // [%] 
        public stru_Vector3 dualrate { get; set; } // [%] 

        public stru_stick()
        {
            clearance = new stru_Vector3();
            expo = new stru_Vector3();
            dualrate = new stru_Vector3();

            clearance.vect3 = new Vector3 { x = 0.03f, y = 0.03f, z = 0.03f }; // bank 1 2 3 
            //clearance.min = 0.00f;
            //clearance.max = 0.50f;
            clearance.hint = "Stick center position clearance";
            clearance.comment = "";
            clearance.unit = "0...1";

            expo.vect3 = new Vector3 { x = 20f, y = 20f, z = 20f }; // bank 1 2 3
            //expo.min = 0.00f;
            //expo.max = 100f;
            expo.hint = "Stick expo";
            expo.comment = "";
            expo.unit = "%";

            dualrate.vect3 = new Vector3 { x = 100f, y = 100f, z = 100f }; // bank 1 2 3
            //dualrate.min = 0f;
            //dualrate.max = 100f;
            dualrate.hint = "Stick dualrate";
            dualrate.comment = "";
            dualrate.unit = "%";
        }
    }
    // ##################################################################################



    // ##################################################################################
    // switch parameter
    // ##################################################################################
    [Serializable]
    public class stru_switch
    {
        public stru_list type { get; set; } // [0,1] 

        public stru_switch()
        {
            type = new stru_list();
        }
    }
    // ##################################################################################



    // ##################################################################################
    // switch-0 parameter
    // ##################################################################################
    [Serializable]
    public class stru_switch0 : stru_switch
    {
        public stru_switch0()
        {
            type.val = 1;
            type.str = new List<string> { "Switch", "Button"};
            type.hint = "Switch-0 type: 0=>switch, 1=>button  (rising flank trigger)";
            type.comment = "";
            type.unit = "";
        }
    }
    // ##################################################################################



    // ##################################################################################
    // switch-1 parameter
    // ##################################################################################
    [Serializable]
    public class stru_switch1 : stru_switch
    {
        public stru_switch1()
        {
            type.val = 1;
            type.str = new List<string> { "Switch", "Button" };
            type.hint = "Switch-1 type: 0=>switch, 1=>button  (rising flank trigger)";
            type.comment = "";
            type.unit = "";
        }
    }
    // ##################################################################################



    // ##################################################################################
    // transmitter parameter
    // ##################################################################################
    [Serializable]
    public class stru_transmitter
    {
        public stru_float countdown_minutes { get; set; }// [min] 
        public stru_float countdown_volume { get; set; } // [%]
        public stru_stick stick_roll { get; set; }// [] Stick-roll
        public stru_stick stick_pitch { get; set; } // []  Stick-pitch
        public stru_stick stick_yaw { get; set; } // []  Stick-yaw
        public stru_stick stick_collective { get; set; } // []  Stick-collective
        public stru_switch0 switch0 { get; set; }
        public stru_switch1 switch1 { get; set; }

        public stru_transmitter()
        {
            countdown_minutes = new stru_float();
            countdown_volume = new stru_float();

            countdown_minutes.val = 6.00f; //7.50f;
            countdown_minutes.min = 0.00f;
            countdown_minutes.max = 30.0f;
            countdown_minutes.hint = "Transmitter countdown timer";
            countdown_minutes.comment = "";
            countdown_minutes.unit = "min";

            countdown_volume.val = 70.00f;
            countdown_volume.min = 0.000f;
            countdown_volume.max = 100.0f;
            countdown_volume.hint = "Transmitter's audio volume";
            countdown_volume.comment = "";
            countdown_volume.unit = "%";

            stick_roll = new stru_stick();
            stick_pitch = new stru_stick();
            stick_yaw = new stru_stick();
            stick_collective = new stru_stick();
            switch0 = new stru_switch0();
            switch1 = new stru_switch1();
        }

    }
    // ##################################################################################



    // ##################################################################################
    // helicopter parameter
    // ##################################################################################
    [Serializable]
    public class stru_helicopter
    {
        public string name;

        /// <summary> Paths (e.g. "helicopter/mass_total", "tuning/...") of the physics parameters pinned to the in-sim overlay. The pins of the helicopter and of the tuning tab live here. Always written. </summary>
        public List<string> pinned_parameters { get; set; }

        public stru_visual_effects visual_effects { get; set; }
        public stru_audio_sources audio_sources { get; set; }

        public stru_helicopter()
        {
            pinned_parameters = new List<string>();
            name = "Logo600SE_V3";



            visual_effects = new stru_visual_effects();
            audio_sources = new stru_audio_sources();



        }
    }
    // ##################################################################################



    // ##################################################################################
    // helicopter and transmitter
    // ##################################################################################
    [Serializable]
    public class stru_transmitter_and_helicopter
    {
        public stru_transmitter transmitter { get; set; }
        public stru_helicopter helicopter { get; set; }

        public stru_transmitter_and_helicopter()
        {
            transmitter = new stru_transmitter();
            helicopter = new stru_helicopter();
        }
    }
    // ##################################################################################



    // ##################################################################################
    // main parameter 
    // ##################################################################################
    [Serializable]
    public class Parameter
    {
        public stru_simulation simulation { get; set; }
        public stru_scenery scenery { get; set; }
        public stru_transmitter_and_helicopter transmitter_and_helicopter { get; set; }

        public Parameter()
        {
            simulation = new stru_simulation();
            scenery = new stru_scenery();
            transmitter_and_helicopter = new stru_transmitter_and_helicopter();
        }

    }
    // ##################################################################################



}


