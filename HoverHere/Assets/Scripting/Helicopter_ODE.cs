// ##################################################################################
// Free RC helicopter Simulator
// 20.01.2020 
// Copyright (c) zulu
//
// Unity c# code
// ##################################################################################
//
// Documents
//  Helicopter
//      115€: Cai, Guowei, Chen, Ben M., Lee, Tong Heng  (https://www.springer.com/de/book/9780857296344) 2011_Book_UnmannedRotorcraftSystems.pdf
//      FREE: Vladislav Gavrilets (https://core.ac.uk/download/pdf/4385472.pdf)  Dynamic Model for aMiniature Aerobatic Helicopter
//      FREE: Simon Lindblom & Adam Lundmark (http://liu.diva-portal.org/smash/get/diva2:821251/FULLTEXT01.pdf) Modelling and control of a hexarotor UAV
//      FREE: Martin Insulander (https://www.researchgate.net/publication/305723278_Development_of_a_Helicopter_Simulation_for_Operator_Interface_Research) Development of a Helicopter Simulation for Operator Interface Research
//      FREE: Heffley, Robert K. (https://ntrs.nasa.gov/search.jsp?R=19870015897) STUDY OF HELICOPTER ROLL CONTROL EFFECTIVENESS CRITERIA
// Brushless
//      FREE: Prof. Yon-Ping Chen (http://ocw.nctu.edu.tw/course/dssi032/DSSI_2.pdf) Modeling of DC Motor
//      FREE: http://www.drivecalc.de/
//            https://www.ecalc.ch/
//
// Solving ODEs in Unity:
//      FREE: https://joinerda.github.io/Solving-ODEs-in-Unity/ main program structure based on his examlpe
//      FREE: https://joinerda.github.io/Threading-In-Unity/ main program structure based on his examlpe
//
//
// https://www.researchgate.net/publication/220806807_Aggressive_Maneuvering_Flight_Tests_of_a_Miniature_Robotic_Helicopter ???
// http://www.ampere-lyon.fr/IMG/pdf/phd_book_skandertaamallah_final.pdf ???
//
// Ascii text generator
// http://patorjk.com/software/taag/#p=display&f=Doh&t=ODE
//
// 
// ##################################################################################
//  Collsion does not work in build -> check http://docs.unity3d.com/Manual/LogFiles.html
// ##################################################################################
// XML https://gram.gs/gramlog/xml-serialization-and-deserialization-in-unity/


using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;
using System.IO;
using Common;
using System.Xml;
using System.Xml.Serialization;
using Parameter;
//using Newtonsoft.Json;
using Rotor;
//using MathNet.Numerics.LinearAlgebra;


namespace Helisimulator
{

    // ##################################################################################
    //                                            bbbbbbbb                                                                                                                                      
    //    DDDDDDDDDDDDD                           b::::::b                                                                           lllllll                                                    
    //    D::::::::::::DDD                        b::::::b                                                                           l:::::l                                                    
    //    D:::::::::::::::DD                      b::::::b                                                                           l:::::l                                                    
    //    DDD:::::DDDDD:::::D                      b:::::b                                                                           l:::::l                                                    
    //      D:::::D    D:::::D     eeeeeeeeeeee    b:::::bbbbbbbbb    uuuuuu    uuuuuu     ggggggggg   ggggg         cccccccccccccccc l::::l   aaaaaaaaaaaaa      ssssssssss       ssssssssss   
    //      D:::::D     D:::::D  ee::::::::::::ee  b::::::::::::::bb  u::::u    u::::u    g:::::::::ggg::::g       cc:::::::::::::::c l::::l   a::::::::::::a   ss::::::::::s    ss::::::::::s  
    //      D:::::D     D:::::D e::::::eeeee:::::eeb::::::::::::::::b u::::u    u::::u   g:::::::::::::::::g      c:::::::::::::::::c l::::l   aaaaaaaaa:::::ass:::::::::::::s ss:::::::::::::s 
    //      D:::::D     D:::::De::::::e     e:::::eb:::::bbbbb:::::::bu::::u    u::::u  g::::::ggggg::::::gg     c:::::::cccccc:::::c l::::l            a::::as::::::ssss:::::ss::::::ssss:::::s
    //      D:::::D     D:::::De:::::::eeeee::::::eb:::::b    b::::::bu::::u    u::::u  g:::::g     g:::::g      c::::::c     ccccccc l::::l     aaaaaaa:::::a s:::::s  ssssss  s:::::s  ssssss 
    //      D:::::D     D:::::De:::::::::::::::::e b:::::b     b:::::bu::::u    u::::u  g:::::g     g:::::g      c:::::c              l::::l   aa::::::::::::a   s::::::s         s::::::s      
    //      D:::::D     D:::::De::::::eeeeeeeeeee  b:::::b     b:::::bu::::u    u::::u  g:::::g     g:::::g      c:::::c              l::::l  a::::aaaa::::::a      s::::::s         s::::::s   
    //      D:::::D    D:::::D e:::::::e           b:::::b     b:::::bu:::::uuuu:::::u  g::::::g    g:::::g      c::::::c     ccccccc l::::l a::::a    a:::::assssss   s:::::s ssssss   s:::::s 
    //    DDD:::::DDDDD:::::D  e::::::::e          b:::::bbbbbb::::::bu:::::::::::::::uug:::::::ggggg:::::g      c:::::::cccccc:::::cl::::::la::::a    a:::::as:::::ssss::::::ss:::::ssss::::::s
    //    D:::::::::::::::DD    e::::::::eeeeeeee  b::::::::::::::::b  u:::::::::::::::u g::::::::::::::::g       c:::::::::::::::::cl::::::la:::::aaaa::::::as::::::::::::::s s::::::::::::::s 
    //    D::::::::::::DDD       ee:::::::::::::e  b:::::::::::::::b    uu::::::::uu:::u  gg::::::::::::::g        cc:::::::::::::::cl::::::l a::::::::::aa:::as:::::::::::ss   s:::::::::::ss  
    //    DDDDDDDDDDDDD            eeeeeeeeeeeeee  bbbbbbbbbbbbbbbb       uuuuuuuu  uuuu    gggggggg::::::g          ccccccccccccccccllllllll  aaaaaaaaaa  aaaa sssssssssss      sssssssssss    
    //                                                                                              g:::::g                                                                                     
    //                                                                                  gggggg      g:::::g                                                                                     
    //                                                                                  g:::::gg   gg:::::g                                                                                     
    //                                                                                   g::::::ggg:::::::g                                                                                     
    //                                                                                    gg:::::::::::::g                                                                                      
    // ##################################################################################   ggg::::::ggg                                                                                        
    #region debug_class
    // ##################################################################################
    // debug structure
    // ##################################################################################
    public class ODEDebugClass
    {
        public Vector3 veloLH; // in local frame

        public List<Vector3> contact_positionR { get; set; } // in reference frame
        public List<Vector3> contact_forceR1 { get; set; } // in reference frame
        public List<Vector3> contact_forceR2 { get; set; } // in reference frame
        public List<GameObject> line_object_contact_forceR1 { get; set; }
        public List<GameObject> line_object_contact_forceR2 { get; set; }

        public float mainrotor_v_i;// [m/s]
        public float Theta_col_mr; // [rad]
        public Vector3 mainrotor_forceLH;  // in local frame
        public Vector3 mainrotor_torqueLH; // in local frame
        public Vector3 mainrotor_positionO; // in reference frame
        public Vector3 mainrotor_forceO; // in reference frame
        public GameObject line_object_mainrotor_forceO { get; set; }
        public Vector3 mainrotor_torqueO;// in reference frame
        public GameObject line_object_mainrotor_torqueO { get; set; }
        public Vector3 mainrotor_flapping_stiffness_torqueO; // in reference frame
        public GameObject line_object_mainrotor_flapping_stiffness_torqueO { get; set; }

        public float tailrotor_v_i; // [m/s]
        public float Theta_col_tr; // [rad]
        public Vector3 tailrotor_forceLH; // in local frame
        public Vector3 tailrotor_torqueLH; // in local frame
        public Vector3 tailrotor_positionO; // in reference frame
        public Vector3 tailrotor_forceO; // in reference frame
        public GameObject line_object_tailrotor_forceO { get; set; }
        public Vector3 tailrotor_torqueO; // in reference frame
        public GameObject line_object_tailrotor_torqueO { get; set; }
        public Vector3 tailrotor_flapping_stiffness_torqueO; // in reference frame
        public GameObject line_object_tailrotor_flapping_stiffness_torqueO { get; set; }

        public float propeller_v_i; // [m/s]
        public float Theta_col_pr; // [rad]
        public Vector3 propeller_forceLH; // in local frame
        public Vector3 propeller_torqueLH; // in local frame
        public Vector3 propeller_positionO; // in reference frame
        public Vector3 propeller_forceO; // in reference frame
        public GameObject line_object_propeller_forceO { get; set; }
        public Vector3 propeller_torqueO; // in reference frame
        public GameObject line_object_propeller_torqueO { get; set; }

        public List<Vector3> booster_forceLH { get; set; } // in local frame
        public List<Vector3> booster_positionO { get; set; } // in reference frame
        public List<Vector3> booster_forceO { get; set; } // in reference frame
        public List<GameObject> line_object_booster_forceO { get; set; }

        public Vector3 drag_on_fuselage_positionO { get; set; } // in reference frame
        public Vector3 drag_on_fuselage_drag_on_fuselage_forceO { get; set; } // in reference frame
        public GameObject line_object_drag_on_fuselage_drag_on_fuselage_forceO { get; set; }

        public Vector3 force_on_horizontal_fin_positionO { get; set; } // in reference frame
        public Vector3 force_on_horizontal_fin_forceO { get; set; } // in reference frame
        public GameObject line_object_force_on_horizontal_fin_forceO { get; set; }

        public Vector3 force_on_vertical_fin_positionO { get; set; } // in reference frame
        public Vector3 force_on_vertical_fin_forceO { get; set; } // in reference frame
        public GameObject line_object_force_on_vertical_fin_forceO { get; set; }

        public Vector3 force_on_horizontal_wing_left_positionO { get; set; } // in reference frame
        public Vector3 force_on_horizontal_wing_left_forceO { get; set; } // in reference frame
        public GameObject line_object_force_on_horizontal_wing_left_forceO { get; set; }

        public Vector3 force_on_horizontal_wing_right_positionO { get; set; } // in reference frame
        public Vector3 force_on_horizontal_wing_right_forceO { get; set; } // in reference frame
        public GameObject line_object_force_on_horizontal_wing_right_forceO { get; set; }


        public string debug_text = "";
        public float P_mr_pr, P_mr_i, P_mr_pa, P_mr_c; // mainrotor power calculation results
        public float P_tr_pr, P_tr_i, P_tr_pa, P_tr_c; // tailrotor power calculation results
        public float P_pr_pr, P_pr_i, P_pr_pa, P_pr_c; // propeller power calculation results

        public float turbulence_mr;
        public float vortex_ring_use_mr;
        public float vortex_ring_state_mr;
        public float vortex_ring_Vz_scaled_mr;
        public float vortex_ring_Vx_scaled_mr;
        public float ground_effect_mr;
        public float flap_up_mr;
        //public float stall_mr;

        public float turbulence_tr;
        public float vortex_ring_use_tr;
        public float vortex_ring_state_tr;
        public float vortex_ring_Vz_scaled_tr;
        public float vortex_ring_Vx_scaled_tr;
        public float ground_effect_tr;
        public float flap_up_tr;
        //public float stall_tr;

        public float turbulence_pr;
        public float vortex_ring_use_pr;
        public float vortex_ring_state_pr;
        public float vortex_ring_Vz_scaled_pr;
        public float vortex_ring_Vx_scaled_pr;
        public float ground_effect_pr;
        public float flap_up_pr;
        //public float stall_pr;


        public List<List<GameObject>> line_object_BEMT_blade_segment_velocity { get; set; }
        public List<List<GameObject>> line_object_BEMT_blade_segment_thrust { get; set; }
        public List<List<GameObject>> line_object_BEMT_blade_segment_torque { get; set; }
        public List<List<Vector3>> BEMT_blade_segment_position { get; set; } 
        public List<List<Vector3>> BEMT_blade_segment_velocity { get; set; }
        public List<List<Vector3>> BEMT_blade_segment_thrust { get; set; }
        public List<List<Vector3>> BEMT_blade_segment_torque { get; set; }
    }
    // ##################################################################################
    #endregion





    // ##################################################################################
    //    MMMMMMMM               MMMMMMMM                    iiii                                                lllllll                                                    
    //    M:::::::M             M:::::::M                   i::::i                                               l:::::l                                                    
    //    M::::::::M           M::::::::M                    iiii                                                l:::::l                                                    
    //    M:::::::::M         M:::::::::M                                                                        l:::::l                                                    
    //    M::::::::::M       M::::::::::M  aaaaaaaaaaaaa   iiiiiiinnnn  nnnnnnnn                 cccccccccccccccc l::::l   aaaaaaaaaaaaa      ssssssssss       ssssssssss   
    //    M:::::::::::M     M:::::::::::M  a::::::::::::a  i:::::in:::nn::::::::nn             cc:::::::::::::::c l::::l   a::::::::::::a   ss::::::::::s    ss::::::::::s  
    //    M:::::::M::::M   M::::M:::::::M  aaaaaaaaa:::::a  i::::in::::::::::::::nn           c:::::::::::::::::c l::::l   aaaaaaaaa:::::ass:::::::::::::s ss:::::::::::::s 
    //    M::::::M M::::M M::::M M::::::M           a::::a  i::::inn:::::::::::::::n         c:::::::cccccc:::::c l::::l            a::::as::::::ssss:::::ss::::::ssss:::::s
    //    M::::::M  M::::M::::M  M::::::M    aaaaaaa:::::a  i::::i  n:::::nnnn:::::n         c::::::c     ccccccc l::::l     aaaaaaa:::::a s:::::s  ssssss  s:::::s  ssssss 
    //    M::::::M   M:::::::M   M::::::M  aa::::::::::::a  i::::i  n::::n    n::::n         c:::::c              l::::l   aa::::::::::::a   s::::::s         s::::::s      
    //    M::::::M    M:::::M    M::::::M a::::aaaa::::::a  i::::i  n::::n    n::::n         c:::::c              l::::l  a::::aaaa::::::a      s::::::s         s::::::s   
    //    M::::::M     MMMMM     M::::::Ma::::a    a:::::a  i::::i  n::::n    n::::n         c::::::c     ccccccc l::::l a::::a    a:::::assssss   s:::::s ssssss   s:::::s 
    //    M::::::M               M::::::Ma::::a    a:::::a i::::::i n::::n    n::::n         c:::::::cccccc:::::cl::::::la::::a    a:::::as:::::ssss::::::ss:::::ssss::::::s
    //    M::::::M               M::::::Ma:::::aaaa::::::a i::::::i n::::n    n::::n          c:::::::::::::::::cl::::::la:::::aaaa::::::as::::::::::::::s s::::::::::::::s 
    //    M::::::M               M::::::M a::::::::::aa:::ai::::::i n::::n    n::::n           cc:::::::::::::::cl::::::l a::::::::::aa:::as:::::::::::ss   s:::::::::::ss  
    //    MMMMMMMM               MMMMMMMM  aaaaaaaaaa  aaaaiiiiiiii nnnnnn    nnnnnn             ccccccccccccccccllllllll  aaaaaaaaaa  aaaa sssssssssss      sssssssssss    
    // ##################################################################################
    public class Helicopter_ODE
    {


        // ##################################################################################
        //  PPPPPPPPPPPPPPPPP                                                                                                           tttt                                                      
        //  P::::::::::::::::P                                                                                                       ttt:::t                                                      
        //  P::::::PPPPPP:::::P                                                                                                      t:::::t                                                      
        //  PP:::::P     P:::::P                                                                                                     t:::::t                                                      
        //    P::::P     P:::::Paaaaaaaaaaaaa  rrrrr   rrrrrrrrr   aaaaaaaaaaaaa      mmmmmmm    mmmmmmm       eeeeeeeeeeee    ttttttt:::::ttttttt        eeeeeeeeeeee    rrrrr   rrrrrrrrr       
        //    P::::P     P:::::Pa::::::::::::a r::::rrr:::::::::r  a::::::::::::a   mm:::::::m  m:::::::mm   ee::::::::::::ee  t:::::::::::::::::t      ee::::::::::::ee  r::::rrr:::::::::r      
        //    P::::PPPPPP:::::P aaaaaaaaa:::::ar:::::::::::::::::r aaaaaaaaa:::::a m::::::::::mm::::::::::m e::::::eeeee:::::eet:::::::::::::::::t     e::::::eeeee:::::eer:::::::::::::::::r     
        //    P:::::::::::::PP           a::::arr::::::rrrrr::::::r         a::::a m::::::::::::::::::::::me::::::e     e:::::etttttt:::::::tttttt    e::::::e     e:::::err::::::rrrrr::::::r    
        //    P::::PPPPPPPPP      aaaaaaa:::::a r:::::r     r:::::r  aaaaaaa:::::a m:::::mmm::::::mmm:::::me:::::::eeeee::::::e      t:::::t          e:::::::eeeee::::::e r:::::r     r:::::r    
        //    P::::P            aa::::::::::::a r:::::r     rrrrrrraa::::::::::::a m::::m   m::::m   m::::me:::::::::::::::::e       t:::::t          e:::::::::::::::::e  r:::::r     rrrrrrr    
        //    P::::P           a::::aaaa::::::a r:::::r           a::::aaaa::::::a m::::m   m::::m   m::::me::::::eeeeeeeeeee        t:::::t          e::::::eeeeeeeeeee   r:::::r                
        //    P::::P          a::::a    a:::::a r:::::r          a::::a    a:::::a m::::m   m::::m   m::::me:::::::e                 t:::::t    tttttte:::::::e            r:::::r                
        //  PP::::::PP        a::::a    a:::::a r:::::r          a::::a    a:::::a m::::m   m::::m   m::::me::::::::e                t::::::tttt:::::te::::::::e           r:::::r                
        //  P::::::::P        a:::::aaaa::::::a r:::::r          a:::::aaaa::::::a m::::m   m::::m   m::::m e::::::::eeeeeeee        tt::::::::::::::t e::::::::eeeeeeee   r:::::r                
        //  P::::::::P         a::::::::::aa:::ar:::::r           a::::::::::aa:::am::::m   m::::m   m::::m  ee:::::::::::::e          tt:::::::::::tt  ee:::::::::::::e   r:::::r                
        //  PPPPPPPPPP          aaaaaaaaaa  aaaarrrrrrr            aaaaaaaaaa  aaaammmmmm   mmmmmm   mmmmmm    eeeeeeeeeeeeee            ttttttttttt      eeeeeeeeeeeeee   rrrrrrr                  
        // ##################################################################################
        // Fields
        // ##################################################################################
        #region parameter

        public Parameter.Parameter par_temp = new Parameter.Parameter();
        /// <summary>The physics parameters (owned by Helicopter_Main, set in its Awake). The C# physics classes in par / par_temp are obsolete and go away with the C# physics.</summary>
        public HoverHere.Native.NativeParameterSet native_parameters;
        public Parameter.Parameter par = new Parameter.Parameter();

        public double[] x_states;

        //static int log_output_frequency = 0;


        public ODEDebugClass ODEDebug = new ODEDebugClass();
        public float thrust_mr_for_rotordisc_conical_deformation; // [N]  
        public float sound_volume_motor; // [-] 
        public float sound_volume_mainrotor; // [-] mainrotor
        public float sound_volume_tailrotor; // [-] tailrotor
        public float sound_volume_mainrotor_stall; // [-] mainrotor
        public float sound_volume_tailrotor_stall; // [-] tailrotor
        public bool flag_motor_enabled = true; // [-]
        public int flight_bank = 0; // [-]
        public float engine_restart_time; // [sec]
        public float engine_restart_time_stopped_time; // [sec]
        public enum flag_motor_start_speed { slow, fast };
        public flag_motor_start_speed flag_motor_start_slow_or_fast = flag_motor_start_speed.slow; // [-]


        public Common.Helper.GroundMesh ground_mesh; // public: the native physics adapter takes over the same mesh


        public float collision_positions_landing_gear_left_rising_offset; //[m]
        public float collision_positions_landing_gear_right_rising_offset; //[m]
        public float collision_positions_landing_gear_steering_center_rising_offset; //[m]
        public float collision_positions_landing_gear_steering_left_rising_offset; //[m]
        public float collision_positions_landing_gear_steering_right_rising_offset; //[m]

        public bool collision_force_too_high_flag = false; 

        // debug variables
        public void Update_ODE_Debug_Variables()
        {
            ODEDebug.veloLH = new Vector3();

            int count = native_parameters.Values.helicopter.collision.positions_usual.count +
                        native_parameters.Values.helicopter.collision.positions_left.count + 
                        native_parameters.Values.helicopter.collision.positions_right.count +
                        native_parameters.Values.helicopter.collision.positions_steering_center.count +
                        native_parameters.Values.helicopter.collision.positions_steering_left.count +
                        native_parameters.Values.helicopter.collision.positions_steering_right.count;

            ODEDebug.contact_positionR = new List<Vector3>(new Vector3[count]);
            ODEDebug.contact_forceR1 = new List<Vector3>(new Vector3[count]);
            ODEDebug.contact_forceR2 = new List<Vector3>(new Vector3[count]);
            ODEDebug.line_object_contact_forceR1 = new List<GameObject>(new GameObject[count]);
            ODEDebug.line_object_contact_forceR2 = new List<GameObject>(new GameObject[count]);

            ODEDebug.mainrotor_forceLH = new Vector3();
            ODEDebug.mainrotor_torqueLH = new Vector3();
            ODEDebug.mainrotor_positionO = new Vector3();
            ODEDebug.mainrotor_forceO = new Vector3();
            ODEDebug.mainrotor_torqueO = new Vector3();
            ODEDebug.mainrotor_flapping_stiffness_torqueO = new Vector3();

            ODEDebug.tailrotor_forceLH = new Vector3();
            ODEDebug.tailrotor_torqueLH = new Vector3();
            ODEDebug.tailrotor_positionO = new Vector3();
            ODEDebug.tailrotor_forceO = new Vector3();
            ODEDebug.tailrotor_torqueO = new Vector3();
            ODEDebug.tailrotor_flapping_stiffness_torqueO = new Vector3();

            ODEDebug.propeller_positionO = new Vector3();
            ODEDebug.propeller_forceO = new Vector3();
            ODEDebug.propeller_torqueO = new Vector3();

            if((native_parameters.Values.helicopter.booster.booster_symmetric != 0) == false)
                count = 1;
            else
                count = 2;
            ODEDebug.booster_forceLH = new List<Vector3>(new Vector3[count]);
            ODEDebug.booster_positionO = new List<Vector3>(new Vector3[count]);
            ODEDebug.booster_forceO = new List<Vector3>(new Vector3[count]);
            ODEDebug.line_object_booster_forceO = new List<GameObject>(new GameObject[count]);

            ODEDebug.drag_on_fuselage_positionO = new Vector3();
            ODEDebug.drag_on_fuselage_drag_on_fuselage_forceO = new Vector3();

            ODEDebug.force_on_horizontal_fin_positionO = new Vector3();
            ODEDebug.force_on_horizontal_fin_forceO = new Vector3();

            ODEDebug.force_on_vertical_fin_positionO = new Vector3();
            ODEDebug.force_on_vertical_fin_forceO = new Vector3();

            ODEDebug.force_on_horizontal_wing_left_positionO = new Vector3();
            ODEDebug.force_on_horizontal_wing_left_forceO = new Vector3();

            ODEDebug.force_on_horizontal_wing_right_positionO = new Vector3();
            ODEDebug.force_on_horizontal_wing_right_forceO = new Vector3();



            ODEDebug.line_object_BEMT_blade_segment_velocity = new List<List<GameObject>>();
            ODEDebug.line_object_BEMT_blade_segment_thrust = new List<List<GameObject>>();
            ODEDebug.line_object_BEMT_blade_segment_torque = new List<List<GameObject>>();
            ODEDebug.BEMT_blade_segment_position = new List<List<Vector3>>(); 
            ODEDebug.BEMT_blade_segment_velocity = new List<List<Vector3>>();
            ODEDebug.BEMT_blade_segment_thrust = new List<List<Vector3>>();
            ODEDebug.BEMT_blade_segment_torque = new List<List<Vector3>>();

            int r_n = 4;  // radial steps - (polar coordiantes)
            int c_n = 10; // circumferencial steps - (polar coordiantes) - number of virtual blades
            for (int r = 0; r < r_n; r++)
            {
                ODEDebug.line_object_BEMT_blade_segment_velocity.Add(new List<GameObject>());
                ODEDebug.line_object_BEMT_blade_segment_thrust.Add(new List<GameObject>());
                ODEDebug.line_object_BEMT_blade_segment_torque.Add(new List<GameObject>());
                ODEDebug.BEMT_blade_segment_position.Add(new List<Vector3>()); 
                ODEDebug.BEMT_blade_segment_velocity.Add(new List<Vector3>());
                ODEDebug.BEMT_blade_segment_thrust.Add(new List<Vector3>());
                ODEDebug.BEMT_blade_segment_torque.Add(new List<Vector3>());


                for (int c = 0; c < c_n; c++)
                {
                    ODEDebug.line_object_BEMT_blade_segment_velocity[r].Add(new GameObject());
                    ODEDebug.line_object_BEMT_blade_segment_thrust[r].Add(new GameObject());
                    ODEDebug.line_object_BEMT_blade_segment_torque[r].Add(new GameObject());
                    ODEDebug.BEMT_blade_segment_position[r].Add(new Vector3()); 
                    ODEDebug.BEMT_blade_segment_velocity[r].Add(new Vector3());
                    ODEDebug.BEMT_blade_segment_thrust[r].Add(new Vector3());
                    ODEDebug.BEMT_blade_segment_torque[r].Add(new Vector3());

                }
            }
        }
        // ##################################################################################   




        // ##################################################################################
        // variables declaration 
        // ##################################################################################
        //private double torque_bo = 0; // [Nm] booster torque 
        //public Vector3 veloLH { get; protected set; } // = Vector3.zero; // [m/sec]
        //private Vector3 omegaO = Vector3.zero; // [rad/sec]
        public double Theta_col_mr { get; protected set; } // [rad]
        public double Theta_col_tr { get; protected set; } // [rad]
        public double Theta_col_pr { get; protected set; } // [rad]
        // landing gear or skids on the left side, on the right side and "usual" collision points in reference coordinate system
        readonly private List<Vector3> point_positionL = new List<Vector3>(); // local coordinate system

        public Helper.stru_AABB helicopters_aabb;

        public double I_mo; // [A]


        public bool flag_freewheeling { get; set; } // Brushless freewheeling 

        //float flapping_torque_x_mr_LR; // [Nm] around x axis  -- flapping_b_s_L
        //float flapping_torque_z_mr_LR; // [Nm] around z axis  -- flapping_a_s_L
        //float flapping_torque_x_tr_LR; // [Nm] around x axis  -- flapping_b_s_L
        //float flapping_torque_z_tr_LR; // [Nm] around z axis  -- flapping_a_s_L




        // ##################################################################################
        // read state variables
        // ##################################################################################
        private double q0; // [-] w quaternion orientation real
        private double q1; // [-] x quaternion orientation imag i
        private double q2; // [-] y quaternion orientation imag j
        private double q3; // [-] z quaternion orientation imag k





        // ##################################################################################


        // ##################################################################################
        // user input
        // ##################################################################################

        // ##################################################################################


        // ##################################################################################
        // collect the resulting forces in y-direction (upwards) for the animation of the deformation 
        // of the landing gears or skids on left and right side
        // ##################################################################################

        public float force_y_gear_or_skid_leftLH; // local coordiante system - right handed
        public float force_y_gear_or_skid_rightLH; // local coordiante system - right handed
        public float force_y_gear_or_support_steering_centerLH; // local coordiante system - right handed
        public float force_y_gear_or_support_steering_leftLH; // local coordiante system - right handed
        public float force_y_gear_or_support_steering_rightLH; // local coordiante system - right handed
        // ##################################################################################


        // ##################################################################################
        // wheel/gear rotation distance to visualize rotation, while rolling on ground
        // ##################################################################################


        public float wheel_rolling_distance_left; // wheel rotation distance (integral/summed value) for rolling
        public float wheel_rolling_distance_right; // wheel rotation distance (integral/summed value) for rolling 
        public float wheel_rolling_distance_steering_center; // wheel rotation distance (integral/summed value) for rolling
        public float wheel_rolling_distance_steering_left; // wheel rotation distance (integral/summed value) for rolling
        public float wheel_rolling_distance_steering_right; // wheel rotation distance (integral/summed value) for rolling
        // ################################################################################## 


        // ##################################################################################
        // center,left,right wheel/gear steering direction
        // ##################################################################################

        public float wheel_steering_center; //
        public float wheel_steering_left; //
        public float wheel_steering_right; //

        public bool wheel_steering_center_lock_to_initial_direction = false; // if wheel gets raised it should rotate to inital position, thus it fits into housing
        public bool wheel_steering_left_lock_to_initial_direction = false; // if wheel gets raised it should rotate to inital position, thus it fits into housing
        public bool wheel_steering_right_lock_to_initial_direction = false; // if wheel gets raised it should rotate to inital position, thus it fits into housing

        // ################################################################################## 



        // ##################################################################################
        // stiction model - not implemented yet in V2.1 (only friction)         TODO
        // ##################################################################################

        public enum Wheels_Status_Variants
        {
            lowered,
            raised
        }
        public Wheels_Status_Variants wheel_status;

        public float wheel_brake_target = 0; // [0, 1]  (public: read by the native physics adapter)
        public float wheel_brake_strength { get; set; } // [0...1]
        // ##################################################################################



        // ##################################################################################
        // rotating unbalance of mainrotor during startup
        // ##################################################################################
        // ##################################################################################



        // ##################################################################################
        // rotor's ground effect
        // ##################################################################################
        private float ground_effect_mainrotor_hub_distance_to_ground; // [m]
        private Vector3 ground_effect_mainrotor_triangle_normalR; // [-]
        // ##################################################################################

        // ##################################################################################
        // mainrotor-disc BEMT  
        // ##################################################################################
        private Vector3 T_stiffLR_CH = new Vector3(0, 0, 0); // [Nm]
        private Vector3 T_stiffLR_LD = new Vector3(0, 0, 0); // [Nm]
        private Vector3 T_dampLR_LD = new Vector3(0, 0, 0); // [Nm]
        public Matrix4x4 A_OLDnorot;
        public Vector3[,] r_LBO_O = new Vector3[4, 10]; // [m]
        public Vector3[,] dr_LBO_O_dt = new Vector3[4, 10]; // [m/s]
        public Vector3[,] dr_LBO_LB_dt = new Vector3[4, 10]; // [m/s]
        public Vector3[,] F_LB_O_thrust = new Vector3[4, 10]; // [N]
        public Vector3[,] F_LB_O_torque = new Vector3[4, 10]; // [Nm]
        public Vector3 F_thrustsumLD_O = new Vector3(); // [N]
        public Vector3 F_torquesumLD_LD = new Vector3(); // [Nm]
        public Vector3 F_thrustsumLD_LD = new Vector3(); // [N]
        public float[,] Vi_LD = new float[4, 10]; // [m/sec]
        public float[,] Vi_LD_smoothdamp = new float[4, 10]; // [m/sec]
        public float[,] Vi_LD_smoothdamp_diff = new float[4, 10]; // [m/sec]
        public float[,] Vi_LD_smoothdamp_velocity = new float[4, 10]; // [m/sec]
        public float Vi_mean; // [m/sec]
        private float[] beta = new float[10];
        // ##################################################################################



        // ##################################################################################
        // turbulence
        // ##################################################################################
        System.Random random = new System.Random();
        // ##################################################################################


        //#if UNITY_EDITOR
        //        StreamWriter writer = new StreamWriter("c:\\Temp\\unity_debug_textfile.txt", false);
        //#endif
        #endregion







        // ##################################################################################
        //            CCCCCCCCCCCCC                                                             tttt                                                                            tttt                                               
        //         CCC::::::::::::C                                                          ttt:::t                                                                         ttt:::t                                               
        //       CC:::::::::::::::C                                                          t:::::t                                                                         t:::::t                                               
        //      C:::::CCCCCCCC::::C                                                          t:::::t                                                                         t:::::t                                               
        //     C:::::C       CCCCCC   ooooooooooo   nnnn  nnnnnnnn        ssssssssss   ttttttt:::::ttttttt   rrrrr   rrrrrrrrr   uuuuuu    uuuuuu      ccccccccccccccccttttttt:::::ttttttt       ooooooooooo   rrrrr   rrrrrrrrr   
        //    C:::::C               oo:::::::::::oo n:::nn::::::::nn    ss::::::::::s  t:::::::::::::::::t   r::::rrr:::::::::r  u::::u    u::::u    cc:::::::::::::::ct:::::::::::::::::t     oo:::::::::::oo r::::rrr:::::::::r  
        //    C:::::C              o:::::::::::::::on::::::::::::::nn ss:::::::::::::s t:::::::::::::::::t   r:::::::::::::::::r u::::u    u::::u   c:::::::::::::::::ct:::::::::::::::::t    o:::::::::::::::or:::::::::::::::::r 
        //    C:::::C              o:::::ooooo:::::onn:::::::::::::::ns::::::ssss:::::stttttt:::::::tttttt   rr::::::rrrrr::::::ru::::u    u::::u  c:::::::cccccc:::::ctttttt:::::::tttttt    o:::::ooooo:::::orr::::::rrrrr::::::r
        //    C:::::C              o::::o     o::::o  n:::::nnnn:::::n s:::::s  ssssss       t:::::t          r:::::r     r:::::ru::::u    u::::u  c::::::c     ccccccc      t:::::t          o::::o     o::::o r:::::r     r:::::r
        //    C:::::C              o::::o     o::::o  n::::n    n::::n   s::::::s            t:::::t          r:::::r     rrrrrrru::::u    u::::u  c:::::c                   t:::::t          o::::o     o::::o r:::::r     rrrrrrr
        //    C:::::C              o::::o     o::::o  n::::n    n::::n      s::::::s         t:::::t          r:::::r            u::::u    u::::u  c:::::c                   t:::::t          o::::o     o::::o r:::::r            
        //     C:::::C       CCCCCCo::::o     o::::o  n::::n    n::::nssssss   s:::::s       t:::::t    ttttttr:::::r            u:::::uuuu:::::u  c::::::c     ccccccc      t:::::t    tttttto::::o     o::::o r:::::r            
        //      C:::::CCCCCCCC::::Co:::::ooooo:::::o  n::::n    n::::ns:::::ssss::::::s      t::::::tttt:::::tr:::::r            u:::::::::::::::uuc:::::::cccccc:::::c      t::::::tttt:::::to:::::ooooo:::::o r:::::r            
        //       CC:::::::::::::::Co:::::::::::::::o  n::::n    n::::ns::::::::::::::s       tt::::::::::::::tr:::::r             u:::::::::::::::u c:::::::::::::::::c      tt::::::::::::::to:::::::::::::::o r:::::r            
        //         CCC::::::::::::C oo:::::::::::oo   n::::n    n::::n s:::::::::::ss          tt:::::::::::ttr:::::r              uu::::::::uu:::u  cc:::::::::::::::c        tt:::::::::::tt oo:::::::::::oo  r:::::r            
        //            CCCCCCCCCCCCC   ooooooooooo     nnnnnn    nnnnnn  sssssssssss              ttttttttttt  rrrrrrr                uuuuuuuu  uuuu    cccccccccccccccc          ttttttttttt     ooooooooooo    rrrrrrr            
        // ##################################################################################
        #region constructor
        // ##################################################################################
        // create a class constructor
        // ##################################################################################
        public Helicopter_ODE()
        {
            // state variables
            x_states = new double[37]; // ODE state variables

            par_temp.transmitter_and_helicopter.Update_Calculated_Parameter();
            par.transmitter_and_helicopter.Update_Calculated_Parameter();
        }
        // ##################################################################################
        #endregion





        // ##################################################################################
        //     IIIIIIIIII        CCCCCCCCCCCCC
        //     I::::::::I     CCC::::::::::::C
        //     I::::::::I   CC:::::::::::::::C
        //     II::::::II  C:::::CCCCCCCC::::C
        //       I::::I   C:::::C       CCCCCC
        //       I::::I  C:::::C              
        //       I::::I  C:::::C              
        //       I::::I  C:::::C              
        //       I::::I  C:::::C              
        //       I::::I  C:::::C              
        //       I::::I  C:::::C              
        //       I::::I   C:::::C       CCCCCC
        //     II::::::II  C:::::CCCCCCCC::::C
        //     I::::::::I   CC:::::::::::::::C
        //     I::::::::I     CCC::::::::::::C
        //     IIIIIIIIII        CCCCCCCCCCCCC initial conditions
        // ##################################################################################
        #region initial_conditions
        /// <summary>
        /// Puts the position, orientation and velocities of x_states to the initial position of the scenery and resets the motor start flags.
        /// The physics (rotor speed, flapping, controllers, ...) starts in the native library: Helicopter_NativePhysics.Reset writes the rest of x_states.
        /// </summary>
        public void Set_Initial_Conditions()
        {
            Initial_Position_And_Orientation(out Vector3 r_LHO_O, out Quaternion q_LHO);
            x_states[0] = r_LHO_O.x; // [m]
            x_states[1] = r_LHO_O.y; // [m]
            x_states[2] = r_LHO_O.z; // [m] 
            x_states[3] = q_LHO.w;
            x_states[4] = q_LHO.x;
            x_states[5] = q_LHO.y;
            x_states[6] = q_LHO.z; // unity: x, y, z, w --> [0], [1], [2], [3], ode: w, x, y, z --> [0], [1], [2], [3]
            for (int i = 7; i <= 12; i++)
                x_states[i] = 0; // [m/sec] velocity in reference frame, [rad/sec] local rotational velocity

            if (flag_motor_enabled == false)
            {
                engine_restart_time_stopped_time = 0;
                flag_motor_start_slow_or_fast = flag_motor_start_speed.slow;
            }
        }
        #endregion
        // ##################################################################################









        // ##################################################################################
        //                                                                                                                              dddddddd                 
        //    MMMMMMMM               MMMMMMMM                             tttt         hhhhhhh                                          d::::::d                 
        //    M:::::::M             M:::::::M                          ttt:::t         h:::::h                                          d::::::d                 
        //    M::::::::M           M::::::::M                          t:::::t         h:::::h                                          d::::::d                 
        //    M:::::::::M         M:::::::::M                          t:::::t         h:::::h                                          d:::::d                  
        //    M::::::::::M       M::::::::::M    eeeeeeeeeeee    ttttttt:::::ttttttt    h::::h hhhhh          ooooooooooo       ddddddddd:::::d     ssssssssss   
        //    M:::::::::::M     M:::::::::::M  ee::::::::::::ee  t:::::::::::::::::t    h::::hh:::::hhh     oo:::::::::::oo   dd::::::::::::::d   ss::::::::::s  
        //    M:::::::M::::M   M::::M:::::::M e::::::eeeee:::::eet:::::::::::::::::t    h::::::::::::::hh  o:::::::::::::::o d::::::::::::::::d ss:::::::::::::s 
        //    M::::::M M::::M M::::M M::::::Me::::::e     e:::::etttttt:::::::tttttt    h:::::::hhh::::::h o:::::ooooo:::::od:::::::ddddd:::::d s::::::ssss:::::s
        //    M::::::M  M::::M::::M  M::::::Me:::::::eeeee::::::e      t:::::t          h::::::h   h::::::ho::::o     o::::od::::::d    d:::::d  s:::::s  ssssss 
        //    M::::::M   M:::::::M   M::::::Me:::::::::::::::::e       t:::::t          h:::::h     h:::::ho::::o     o::::od:::::d     d:::::d    s::::::s      
        //    M::::::M    M:::::M    M::::::Me::::::eeeeeeeeeee        t:::::t          h:::::h     h:::::ho::::o     o::::od:::::d     d:::::d       s::::::s   
        //    M::::::M     MMMMM     M::::::Me:::::::e                 t:::::t    tttttth:::::h     h:::::ho::::o     o::::od:::::d     d:::::d ssssss   s:::::s 
        //    M::::::M               M::::::Me::::::::e                t::::::tttt:::::th:::::h     h:::::ho:::::ooooo:::::od::::::ddddd::::::dds:::::ssss::::::s
        //    M::::::M               M::::::M e::::::::eeeeeeee        tt::::::::::::::th:::::h     h:::::ho:::::::::::::::o d:::::::::::::::::ds::::::::::::::s 
        //    M::::::M               M::::::M  ee:::::::::::::e          tt:::::::::::tth:::::h     h:::::h oo:::::::::::oo   d:::::::::ddd::::d s:::::::::::ss  
        //    MMMMMMMM               MMMMMMMM    eeeeeeeeeeeeee            ttttttttttt  hhhhhhh     hhhhhhh   ooooooooooo      ddddddddd   ddddd  sssssssssss   
        // ##################################################################################
        #region methods


        // ##################################################################################
        /// <summary>
        /// calcualte mass centrum point from scenery start position and from helicopter's reference to center of mass position 
        /// also calculate orientations given in scenery and in model's inital orientation (inital frame LI)
        /// </summary>
        /// <param name="r_CO_O"></param>
        /// <param name="q_OC"></param>
        // ##################################################################################
        public void Initial_Position_And_Orientation(out Vector3 r_LHO_O, out Quaternion q_LHO)
        {
            // r_MO_O = r_IO_O + A__OI(q_OI) * r_MI_I
            // A__OM = A__MI(q_CI)  * A__IO(q_IO) = A__OM(q_MI*q_IO)
            Vector3 r_IO_O = Helper.ConvertLeftHandedToRightHandedVector(par.scenery.initial_position.position.vect3); // in world coordinate system, lefthanded converted to righthanded
            Quaternion q__OI = Helper.ConvertLeftHandedToRightHandedQuaternion(Quaternion.Euler(par.scenery.initial_position.orientation.vect3));  // input: Left handed orientation, deg, S312==B213. Then converted to righthanded.  

            Vector3 r_LHI_I = native_parameters.Values.helicopter.reference_to_masscentrum.position.ToVector3(); // in local coordinate system, righthanded
            Quaternion q__ILH = Helper.B321toQuat(native_parameters.Values.helicopter.reference_to_masscentrum.orientation.ToVector3()); // right handed and deg, B321     (B321 is the same as S123)                           

            // r_MO_O = r_IO_O + A__OI(q_OI) * r_MI_I
            r_LHO_O = r_IO_O + Helper.A_LR(q__OI, r_LHI_I); // right handed and [m]

            // A__OM = A_RL( q__MI * q__IO );
            q_LHO = q__OI * q__ILH; // right handed and [rad]   q = q_2.) * q_1.)
        }
        // ##################################################################################



        // ##################################################################################
        // public methods to control simulation
        // ##################################################################################
        public void Toggle_Start_Motor()
        {
            // toggle state
            if (flag_motor_enabled == false)
                Start_Motor();
            else
                Stop_Motor(); 
        }
        public void Start_Motor()
        {
            flag_motor_enabled = true;

            if((Time.time - engine_restart_time_stopped_time) > (float)native_parameters.Values.helicopter.governor.engine_restart_time)
                flag_motor_start_slow_or_fast = flag_motor_start_speed.slow;
            else
                flag_motor_start_slow_or_fast = flag_motor_start_speed.fast;

            engine_restart_time_stopped_time = 0;
        }
        public void Stop_Motor()
        {
            flag_motor_enabled = false;
            engine_restart_time_stopped_time = Time.time;
        }
        public void Wheel_Brake_Enable()
        {
            wheel_brake_target = 1;
        }
        public void Wheel_Brake_Disable()
        {
            wheel_brake_target = 0;
        }
        // ##################################################################################



        // ##################################################################################
        // to speedup collision detection use AABB (Axis-aligned Bounding Boxes).
        // ##################################################################################
        public void Set_AABB_Skybox_Collision_Landing_Mesh(Mesh mesh)
        {
            //if (ground_mesh != null)
            //    ground_mesh.Clear();
            ground_mesh = new Common.Helper.GroundMesh
            {
                vertices = new Vector3[mesh.vertices.Length],
                normals = new Vector3[mesh.normals.Length / 3], // reduce size to number of triangles
                aabb = new Helper.stru_AABB[mesh.normals.Length / 3] // reduce size to number of triangles
            };          
            Vector3[] temp_all_normals = new Vector3[mesh.normals.Length]; // mesh.normals.Length==mesh.vertices.Length
            //ground_mesh.triangles = new int[mesh.triangles.Length];

            //for (int i = 0; i < mesh.vertices.Length; i++)
            //    Debug.Log("mesh.vertices: x=" + mesh.vertices[i].x + " y=" + mesh.vertices[i].y + " z=" + mesh.vertices[i].z + "\n");
            //for (int i = 0; i < mesh.normals.Length; i++)
            //    Debug.Log("mesh.normals: x=" + mesh.normals[i].x + " y=" + mesh.normals[i].y + " z=" + mesh.normals[i].z + "\n");
            //for (int i = 0; i < mesh.triangles.Length; i++)
            //    Debug.Log("mesh.triangles: x=" + mesh.triangles[i] + "\n");

            //System.Array.Copy(mesh.vertices, ground_mesh.vertices, mesh.vertices.Length);
            //System.Array.Copy(mesh.normals, temp_all_normals, mesh.normals.Length);
            ////System.Array.Copy(mesh.triangles, ground_mesh.triangles, mesh.triangles.Length);
            for (int i = 0; i < mesh.vertices.Length; i++)
            {
                ground_mesh.vertices[i] = mesh.vertices[i];
            }
            for (int i = 0; i < mesh.normals.Length; i++)
            {
                temp_all_normals[i] = mesh.normals[i];
            }


            for (int i = 0; i < mesh.vertices.Length; i++)
            {
                ground_mesh.vertices[i].x = -ground_mesh.vertices[i].x;  // mirrored over x, see also collisionobject scale --> -1,1,1
                ground_mesh.vertices[i].z = -ground_mesh.vertices[i].z;  // change from left handed to right handed
            }
            for (int i = 0; i < mesh.normals.Length / 3; i++)
            {
                ground_mesh.normals[i] = temp_all_normals[i * 3]; // reduce size
                ground_mesh.normals[i].x = -ground_mesh.normals[i].x;  // mirrored over x, see also collisionobject scale --> -1,1,1
                ground_mesh.normals[i].z = -ground_mesh.normals[i].z;  // change from left handed to right handed
            }

            // find AABB box for each triangle
            int faces_count = mesh.vertices.Length / 3;
            float min_x, max_x, min_y, max_y, min_z, max_z;
            for (int i = 0; i < faces_count; i++)
            {
                min_x = Mathf.Min(Mathf.Min(ground_mesh.vertices[i * 3 + 0].x, ground_mesh.vertices[i * 3 + 1].x), ground_mesh.vertices[i * 3 + 2].x);
                max_x = Mathf.Max(Mathf.Max(ground_mesh.vertices[i * 3 + 0].x, ground_mesh.vertices[i * 3 + 1].x), ground_mesh.vertices[i * 3 + 2].x);
                min_y = Mathf.Min(Mathf.Min(ground_mesh.vertices[i * 3 + 0].y, ground_mesh.vertices[i * 3 + 1].y), ground_mesh.vertices[i * 3 + 2].y);
                max_y = Mathf.Max(Mathf.Max(ground_mesh.vertices[i * 3 + 0].y, ground_mesh.vertices[i * 3 + 1].y), ground_mesh.vertices[i * 3 + 2].y);
                min_z = Mathf.Min(Mathf.Min(ground_mesh.vertices[i * 3 + 0].z, ground_mesh.vertices[i * 3 + 1].z), ground_mesh.vertices[i * 3 + 2].z);
                max_z = Mathf.Max(Mathf.Max(ground_mesh.vertices[i * 3 + 0].z, ground_mesh.vertices[i * 3 + 1].z), ground_mesh.vertices[i * 3 + 2].z);

                const float additional_size = 0.25f; // [m]
                ground_mesh.aabb[i].r[0] = ((max_x - min_x) / 2) + additional_size; // [m] radius of halfwidth extents (rx,ry,rz)
                ground_mesh.aabb[i].r[1] = ((max_y - min_y) / 2) + additional_size; // [m] 
                ground_mesh.aabb[i].r[2] = ((max_z - min_z) / 2) + additional_size; // [m]
                ground_mesh.aabb[i].c = new Vector3(min_x + ground_mesh.aabb[i].r[0], min_y + ground_mesh.aabb[i].r[1], min_z + ground_mesh.aabb[i].r[2]); // [m] 
            }

            //Debug.Log("ground_mesh.vertices.Length: " + ground_mesh.vertices.Length);
            //Debug.Log("ground_mesh.normals.Length: " + ground_mesh.normals.Length);
            //////Debug.Log("ground_mesh.triangles.Length: " + ground_mesh.triangles.Length);
        }
        // ##################################################################################



        // ##################################################################################
        // to speedup collision detection use AABB (Axis-aligned Bounding Boxes).
        // ##################################################################################
        public void Set_AABB_Helicopter_Collision_Points()
        {
            // to speedup collision detection use AABB (Axis-aligned Bounding Boxes). One singel AABB is definde for the whole helicopter with sikds or gear collsion points:
            point_positionL.Clear(); // local coordinate system
            for (var i = 0; i < par.transmitter_and_helicopter.helicopter.collision.positions_usual.vect3.Count; i++)
                point_positionL.Add(par.transmitter_and_helicopter.helicopter.collision.positions_usual.vect3[i]); // [m]

            for (var i = 0; i < par.transmitter_and_helicopter.helicopter.collision.positions_left.vect3.Count; i++)
                point_positionL.Add(par.transmitter_and_helicopter.helicopter.collision.positions_left.vect3[i]); // [m]

            for (var i = 0; i < par.transmitter_and_helicopter.helicopter.collision.positions_right.vect3.Count; i++)
                point_positionL.Add(par.transmitter_and_helicopter.helicopter.collision.positions_right.vect3[i]); // [m]

            for (var i = 0; i < par.transmitter_and_helicopter.helicopter.collision.positions_steering_center.vect3.Count; i++)
                point_positionL.Add(par.transmitter_and_helicopter.helicopter.collision.positions_steering_center.vect3[i]); // [m]

            for (var i = 0; i < par.transmitter_and_helicopter.helicopter.collision.positions_steering_left.vect3.Count; i++)
                point_positionL.Add(par.transmitter_and_helicopter.helicopter.collision.positions_steering_left.vect3[i]); // [m]

            for (var i = 0; i < par.transmitter_and_helicopter.helicopter.collision.positions_steering_right.vect3.Count; i++)
                point_positionL.Add(par.transmitter_and_helicopter.helicopter.collision.positions_steering_right.vect3[i]); // [m]

            helicopters_aabb = Helper.Set_AABB_Helicopter(point_positionL);
        }
        // ##################################################################################



        // ##################################################################################
        // how fast is a helicopter's local point's translational velocity, expressed in inertial frame (launching missiles need the initial velocity at spawning)
        // ##################################################################################
        public Vector3 Translational_Velocity_At_Local_Point_Expressed_In_Global_Frame_RightHanded(Vector3 point_position_LH)
        {
            // all vectors in right handed system
            Vector3 translational_velocity_O = new Vector3((float)x_states[7], (float)x_states[8], (float)x_states[9]); // [m/sec] right handed system, velocity x in reference frame
            Vector3 rotational_velocity_omega_LH = new Vector3((float)x_states[10], (float)x_states[11], (float)x_states[12]); // [rad/sec] local rotational velocity vector 
            Quaternion q = new Quaternion((float)x_states[4], (float)x_states[5], (float)x_states[6], (float)x_states[3]);  // // [-] w quaternion orientation, unity: x, y, z, w --> [0], [1], [2], [3], ode: w, x, y, z --> [0], [1], [2], [3]

            return Helper.Translational_Velocity_At_Local_Point_Expressed_In_Global_Frame(translational_velocity_O, rotational_velocity_omega_LH, point_position_LH, q);
        }
        // ##################################################################################



        // ##################################################################################
        // how fast is a helicopter's local point's rotational velocity, expressed in inertial frame (launching missiles need the initial velocity at spawning) 
        // ##################################################################################
        public Vector3 Rotational_Velocity_Expressed_In_Global_Frame_RightHanded()
        {
            // all vectors in right handed system
            Vector3 rotational_velocity_omega_LH = new Vector3((float)x_states[10], (float)x_states[11], (float)x_states[12]); // [rad/sec] local rotational velocity vector 
            Quaternion q = new Quaternion((float)x_states[4], (float)x_states[5], (float)x_states[6], (float)x_states[3]);  // // [-] w quaternion orientation, unity: x, y, z, w --> [0], [1], [2], [3], ode: w, x, y, z --> [0], [1], [2], [3]

            return Helper.Rotational_Velocity_Expressed_In_Global_Frame(rotational_velocity_omega_LH, q); // [rad/sec]
        }
        // ##################################################################################



        #endregion
    }


}
