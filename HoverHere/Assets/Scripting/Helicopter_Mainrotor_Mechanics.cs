using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;
using System.IO;
using Common;
using System.Xml;
using System.Xml.Serialization;
using Parameter;
using System.Linq;


namespace Helicopter_Mainrotor_Mechanics
{


    // ##################################################################################                                                                                                                                                                                                                   
    //    VVVVVVVV           VVVVVVVVIIIIIIIIII   SSSSSSSSSSSSSSS UUUUUUUU     UUUUUUUU           AAA               LLLLLLLLLLL                                     lllllll                                                    
    //    V::::::V           V::::::VI::::::::I SS:::::::::::::::SU::::::U     U::::::U          A:::A              L:::::::::L                                     l:::::l                                                    
    //    V::::::V           V::::::VI::::::::IS:::::SSSSSS::::::SU::::::U     U::::::U         A:::::A             L:::::::::L                                     l:::::l                                                    
    //    V::::::V           V::::::VII::::::IIS:::::S     SSSSSSSUU:::::U     U:::::UU        A:::::::A            LL:::::::LL                                     l:::::l                                                    
    //     V:::::V           V:::::V   I::::I  S:::::S             U:::::U     U:::::U        A:::::::::A             L:::::L                       cccccccccccccccc l::::l   aaaaaaaaaaaaa      ssssssssss       ssssssssss   
    //      V:::::V         V:::::V    I::::I  S:::::S             U:::::D     D:::::U       A:::::A:::::A            L:::::L                     cc:::::::::::::::c l::::l   a::::::::::::a   ss::::::::::s    ss::::::::::s  
    //       V:::::V       V:::::V     I::::I   S::::SSSS          U:::::D     D:::::U      A:::::A A:::::A           L:::::L                    c:::::::::::::::::c l::::l   aaaaaaaaa:::::ass:::::::::::::s ss:::::::::::::s 
    //        V:::::V     V:::::V      I::::I    SS::::::SSSSS     U:::::D     D:::::U     A:::::A   A:::::A          L:::::L                   c:::::::cccccc:::::c l::::l            a::::as::::::ssss:::::ss::::::ssss:::::s
    //         V:::::V   V:::::V       I::::I      SSS::::::::SS   U:::::D     D:::::U    A:::::A     A:::::A         L:::::L                   c::::::c     ccccccc l::::l     aaaaaaa:::::a s:::::s  ssssss  s:::::s  ssssss 
    //          V:::::V V:::::V        I::::I         SSSSSS::::S  U:::::D     D:::::U   A:::::AAAAAAAAA:::::A        L:::::L                   c:::::c              l::::l   aa::::::::::::a   s::::::s         s::::::s      
    //           V:::::V:::::V         I::::I              S:::::S U:::::D     D:::::U  A:::::::::::::::::::::A       L:::::L                   c:::::c              l::::l  a::::aaaa::::::a      s::::::s         s::::::s   
    //            V:::::::::V          I::::I              S:::::S U::::::U   U::::::U A:::::AAAAAAAAAAAAA:::::A      L:::::L         LLLLLL    c::::::c     ccccccc l::::l a::::a    a:::::assssss   s:::::s ssssss   s:::::s 
    //             V:::::::V         II::::::IISSSSSSS     S:::::S U:::::::UUU:::::::UA:::::A             A:::::A   LL:::::::LLLLLLLLL:::::L    c:::::::cccccc:::::cl::::::la::::a    a:::::as:::::ssss::::::ss:::::ssss::::::s
    //              V:::::V          I::::::::IS::::::SSSSSS:::::S  UU:::::::::::::UUA:::::A               A:::::A  L::::::::::::::::::::::L     c:::::::::::::::::cl::::::la:::::aaaa::::::as::::::::::::::s s::::::::::::::s 
    //               V:::V           I::::::::IS:::::::::::::::SS     UU:::::::::UU A:::::A                 A:::::A L::::::::::::::::::::::L      cc:::::::::::::::cl::::::l a::::::::::aa:::as:::::::::::ss   s:::::::::::ss  
    //                VVV            IIIIIIIIII SSSSSSSSSSSSSSS         UUUUUUUUU  AAAAAAA                   AAAAAAALLLLLLLLLLLLLLLLLLLLLLLL        ccccccccccccccccllllllll  aaaaaaaaaa  aaaa sssssssssss      sssssssssss    
    // ##################################################################################
    public class Helicopter_Mainrotor_Mechanics 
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
        #region parameter
        // ##################################################################################
        private stru_mainrotor_mechanics mainrotor_mechanics;

        public bool rotor_3d_mechanics_geometry_available = true;
        private stru_gameobject[] blade;
        private stru_gameobject mechanics_fixed;
        private stru_gameobject mechanics_rotating;
        private stru_gameobject[] rod_CB;
        private stru_gameobject[] rod_ED;
        private stru_gameobject[] servoarm_BA;
        private stru_gameobject swashpalte_rotating;
        private stru_gameobject swashpalte_stationary;
        private stru_gameobject ball;
        private stru_gameobject[] rotation_driver_FG;
        private stru_gameobject[] rotation_driver_GH;

        private Vector3 r_KO_O;
        private Vector3 sp_normal_actual;
        private Matrix4x4 Ay_LR_Omega;

        int ab = 0; // to avoid flickering while reading the values from this thread by the main routine two memory blocks are reserved for the result. While one is filled, the other can be read.
        readonly bool[] bank_written = new bool[2]; // a block the kinematics has not written yet holds no pose (zero position and rotation)

        //public readonly float[] sound_volume_servo = new float[4];
        //public readonly float[] sound_pitch_servo = new float[4];
        public readonly float[] servo_sigma = new float[4];
        //public readonly float[] servo_sigma_old = new float[4];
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
        /*public Helicopter_Mainrotor_Mechanics()
        {

        }*/


        // mechanics_xml_path: kinematics file of a helicopter pack (null: Resources)
        public void Initialize(string helicopter_name, string rotor_name, Transform transform, string mechanics_xml_path = null)
        {
            mainrotor_mechanics = new stru_mainrotor_mechanics();

            // load parameter, that are exported from blender
            TextAsset txtAsset = mechanics_xml_path == null ? (TextAsset)Resources.Load(helicopter_name + "_mainrotor_mechanics", typeof(TextAsset)) : null;
            // if this helicopter do not have a rotor-mechanics.xml file use the LOGO600SE-V3 as default mechanics.
            if (txtAsset == null && mechanics_xml_path == null)
                txtAsset = (TextAsset)Resources.Load("Logo600SE_V3_mainrotor_mechanics", typeof(TextAsset));
            // get data
            if (mechanics_xml_path != null)
                mainrotor_mechanics = Helper.IO_XML_Deserialize<stru_mainrotor_mechanics>(mechanics_xml_path);
            else if (txtAsset != null)
                mainrotor_mechanics = Helper.IO_XML_Deserialize<stru_mainrotor_mechanics>(txtAsset);


            // if 3D mechanics-geometry is available, then get the parts
            if (rotor_3d_mechanics_geometry_available == true)
            { 
                blade = new stru_gameobject[2]; for (int i = 0; i < 2; i++) blade[i] = new stru_gameobject();
                mechanics_fixed = new stru_gameobject();
                mechanics_rotating = new stru_gameobject();
                rod_CB = new stru_gameobject[3]; for (int i = 0; i < 3; i++) rod_CB[i] = new stru_gameobject();
                rod_ED = new stru_gameobject[2]; for (int i = 0; i < 2; i++) rod_ED[i] = new stru_gameobject();
                servoarm_BA = new stru_gameobject[3]; for (int i = 0; i < 3; i++) servoarm_BA[i] = new stru_gameobject();
                swashpalte_rotating = new stru_gameobject();
                swashpalte_stationary = new stru_gameobject();
                ball = new stru_gameobject();
                rotation_driver_FG = new stru_gameobject[2]; for (int i = 0; i < 2; i++) rotation_driver_FG[i] = new stru_gameobject();
                rotation_driver_GH = new stru_gameobject[2]; for (int i = 0; i < 2; i++) rotation_driver_GH[i] = new stru_gameobject();

                // assign geometies, that are exported from blender (and allready are added manually to the game)
                foreach (Transform eachChild in transform.gameObject.transform)
                {
                    if (eachChild.name == helicopter_name + "_" + rotor_name + "_" + "Blade0") blade[0].go = eachChild.gameObject;
                    if (eachChild.name == helicopter_name + "_" + rotor_name + "_" + "Blade1") blade[1].go = eachChild.gameObject;
                    if (eachChild.name == helicopter_name + "_" + rotor_name + "_" + "Mechanics_Fixed") mechanics_fixed.go = eachChild.gameObject;
                    if (eachChild.name == helicopter_name + "_" + rotor_name + "_" + "Mechanics_Rotating") mechanics_rotating.go = eachChild.gameObject;
                    if (eachChild.name == helicopter_name + "_" + rotor_name + "_" + "Rod_C0B0") rod_CB[0].go = eachChild.gameObject;
                    if (eachChild.name == helicopter_name + "_" + rotor_name + "_" + "Rod_C1B1") rod_CB[1].go = eachChild.gameObject;
                    if (eachChild.name == helicopter_name + "_" + rotor_name + "_" + "Rod_C2B2") rod_CB[2].go = eachChild.gameObject;
                    if (eachChild.name == helicopter_name + "_" + rotor_name + "_" + "Rod_E0D0") rod_ED[0].go = eachChild.gameObject;
                    if (eachChild.name == helicopter_name + "_" + rotor_name + "_" + "Rod_E1D1") rod_ED[1].go = eachChild.gameObject;
                    if (eachChild.name == helicopter_name + "_" + rotor_name + "_" + "Servoarm_B0A0") servoarm_BA[0].go = eachChild.gameObject;
                    if (eachChild.name == helicopter_name + "_" + rotor_name + "_" + "Servoarm_B1A1") servoarm_BA[1].go = eachChild.gameObject;
                    if (eachChild.name == helicopter_name + "_" + rotor_name + "_" + "Servoarm_B2A2") servoarm_BA[2].go = eachChild.gameObject;
                    if (eachChild.name == helicopter_name + "_" + rotor_name + "_" + "Swashpalte_Rotating") swashpalte_rotating.go = eachChild.gameObject;
                    if (eachChild.name == helicopter_name + "_" + rotor_name + "_" + "Swashpalte_Stationary") swashpalte_stationary.go = eachChild.gameObject;
                    if (eachChild.name == helicopter_name + "_" + rotor_name + "_" + "Ball") ball.go = eachChild.gameObject;
                    if (eachChild.name == helicopter_name + "_" + rotor_name + "_" + "Swashplate_Driver_F0G0") rotation_driver_FG[0].go = eachChild.gameObject;
                    if (eachChild.name == helicopter_name + "_" + rotor_name + "_" + "Swashplate_Driver_G0H0") rotation_driver_GH[0].go = eachChild.gameObject;
                    if (eachChild.name == helicopter_name + "_" + rotor_name + "_" + "Swashplate_Driver_F1G1") rotation_driver_FG[1].go = eachChild.gameObject;
                    if (eachChild.name == helicopter_name + "_" + rotor_name + "_" + "Swashplate_Driver_G1H1") rotation_driver_GH[1].go = eachChild.gameObject;
                }
            }
        }




        // places the 3D objects (double buffered) from the calculated positions; used by Calculate and Apply_Native_Kinematics
        private void Update_3D_Object_Poses()
        {
            float signum;
            if (rotor_3d_mechanics_geometry_available == true)
            {
                if (ab == 0) ab = 1; else ab = 0; // a => memory block 0,  b => memory block 1 

                // stationary objects (nonrotating)
                swashpalte_stationary.localPosition[ab] = Helper.ConvertRightHandedToLeftHandedVector(r_KO_O);
                swashpalte_stationary.localRotation[ab] = Quaternion.LookRotation(Helper.ConvertRightHandedToLeftHandedVector(sp_normal_actual),
                                            Helper.ConvertRightHandedToLeftHandedVector(mainrotor_mechanics.limb_stationary[0].calculated.r_CiO_O - r_KO_O));

                for (int i = 0; i < 3; i++)
                {
                    servoarm_BA[i].localPosition[ab] = Helper.ConvertRightHandedToLeftHandedVector(mainrotor_mechanics.limb_stationary[i].parameter.r_AiO_O);
                    servoarm_BA[i].localRotation[ab] =
                    Quaternion.LookRotation(Helper.ConvertRightHandedToLeftHandedVector(-mainrotor_mechanics.limb_stationary[i].calculated.normal_servo_axis),
                                            Helper.ConvertRightHandedToLeftHandedVector(mainrotor_mechanics.limb_stationary[i].calculated.r_BiO_O - mainrotor_mechanics.limb_stationary[i].parameter.r_AiO_O));

                    rod_CB[i].localPosition[ab] = Helper.ConvertRightHandedToLeftHandedVector(mainrotor_mechanics.limb_stationary[i].calculated.r_BiO_O);
                    rod_CB[i].localRotation[ab] =
                    Quaternion.LookRotation(Helper.ConvertRightHandedToLeftHandedVector(mainrotor_mechanics.limb_stationary[i].calculated.r_CiO_O - mainrotor_mechanics.limb_stationary[i].calculated.r_BiO_O),
                                            Helper.ConvertRightHandedToLeftHandedVector(mainrotor_mechanics.limb_stationary[i].calculated.r_BiO_O - r_KO_O));
                }

                // rotating objects
                mechanics_rotating.localPosition[ab] = Helper.ConvertRightHandedToLeftHandedVector(new Vector3(0, 0, 0));
                mechanics_rotating.localRotation[ab] = Helper.ConvertRightHandedToLeftHandedQuaternion(Ay_LR_Omega.transpose.rotation);

                ball.localPosition[ab] = Helper.ConvertRightHandedToLeftHandedVector(r_KO_O);
                ball.localRotation[ab] = Helper.ConvertRightHandedToLeftHandedQuaternion(Ay_LR_Omega.transpose.rotation);

                swashpalte_rotating.localPosition[ab] = Helper.ConvertRightHandedToLeftHandedVector(r_KO_O);
                swashpalte_rotating.localRotation[ab] =
                    Quaternion.LookRotation(Helper.ConvertRightHandedToLeftHandedVector(sp_normal_actual),
                                            Helper.ConvertRightHandedToLeftHandedVector(mainrotor_mechanics.limb_rotating[0].calculated.r_DiO_O - r_KO_O));

                for (int i = 0; i < 2; i++)
                {
                    rod_ED[i].localPosition[ab] = Helper.ConvertRightHandedToLeftHandedVector(mainrotor_mechanics.limb_rotating[i].calculated.r_DiO_O);
                    rod_ED[i].localRotation[ab] =
                    Quaternion.LookRotation(Helper.ConvertRightHandedToLeftHandedVector(mainrotor_mechanics.limb_rotating[i].calculated.r_EiO_O - mainrotor_mechanics.limb_rotating[i].calculated.r_DiO_O),
                                            Helper.ConvertRightHandedToLeftHandedVector(mainrotor_mechanics.limb_rotating[i].calculated.r_DiO_O - r_KO_O));

                    blade[i].localPosition[ab] = Helper.ConvertRightHandedToLeftHandedVector(new Vector3(0, 0, 0));
                    blade[i].localRotation[ab] =
                    Quaternion.LookRotation(Helper.ConvertRightHandedToLeftHandedVector(mainrotor_mechanics.limb_rotating[i].calculated.n_blade_O),
                                            Helper.ConvertRightHandedToLeftHandedVector(mainrotor_mechanics.limb_rotating[i].calculated.r_EiO_O));
//#if UNITY_EDITOR
//                    if(i==0)
//                        UnityEngine.Debug.Log("blade alpha: " + mainrotor_mechanics.limb_rotating[i].calculated.beta * Mathf.Rad2Deg);
//#endif
                }

                for (int i = 0; i < 2; i++)
                {
                    signum = i == 0 ? -1 : +1;
                    rotation_driver_FG[i].localPosition[ab] = Helper.ConvertRightHandedToLeftHandedVector(mainrotor_mechanics.driver_rotating[i].calculated.r_FiO_O);
                    rotation_driver_FG[i].localRotation[ab] =
                    Quaternion.LookRotation(Helper.ConvertRightHandedToLeftHandedVector(Ay_LR_Omega.transpose * new Vector3(0, 0, signum)),
                                            Helper.ConvertRightHandedToLeftHandedVector(mainrotor_mechanics.driver_rotating[i].calculated.r_GiO_O - mainrotor_mechanics.driver_rotating[i].calculated.r_FiO_O));

                    rotation_driver_GH[i].localPosition[ab] = Helper.ConvertRightHandedToLeftHandedVector(mainrotor_mechanics.driver_rotating[i].calculated.r_GiO_O);
                    rotation_driver_GH[i].localRotation[ab] =
                    Quaternion.LookRotation(Helper.ConvertRightHandedToLeftHandedVector(Ay_LR_Omega.transpose * new Vector3(0, 0, signum)),
                                            Helper.ConvertRightHandedToLeftHandedVector(mainrotor_mechanics.driver_rotating[i].calculated.r_HiO_O - mainrotor_mechanics.driver_rotating[i].calculated.r_GiO_O));

                }
                bank_written[ab] = true;
            }
        }

        // ##################################################################################
        // Native physics (hoverhere.dll): takes the kinematics that the C++ library has calculated (same meaning and the same right handed
        // rotor frame O as the 'calculated' values of Calculate) instead of calculating them here, and moves the 3D objects.
        // ##################################################################################
        public void Apply_Native_Kinematics(float[] sigma, Vector3[] r_BiO_O, Vector3[] r_CiO_O, Vector3 r_KO_O_native, Vector3 sp_normal_native,
                                            Vector3[] r_DiO_O, Vector3[] r_EiO_O, Vector3[] n_blade_O, float[] beta,
                                            Vector3[] r_FiO_O, Vector3[] r_GiO_O, Vector3[] r_HiO_O, float Omega)
        {
            if (rotor_3d_mechanics_geometry_available == false)
            {
                return;
            }
            for (int i = 0; i < 3; i++)
            {
                mainrotor_mechanics.limb_stationary[i].calculated.normal_servo_axis = Helper.QuaternionFromMatrix9x1(mainrotor_mechanics.limb_stationary[i].parameter.A_OLAi) * new Vector3(0, 0, 1);
                mainrotor_mechanics.limb_stationary[i].calculated.r_BiO_O = r_BiO_O[i];
                mainrotor_mechanics.limb_stationary[i].calculated.r_CiO_O = r_CiO_O[i];
                mainrotor_mechanics.limb_stationary[i].calculated.sigma_actual = sigma[i];
                servo_sigma[i] = sigma[i]; // for servo sound
            }
            r_KO_O = r_KO_O_native;
            sp_normal_actual = sp_normal_native;
            for (int i = 0; i < 2; i++)
            {
                mainrotor_mechanics.limb_rotating[i].calculated.r_DiO_O = r_DiO_O[i];
                mainrotor_mechanics.limb_rotating[i].calculated.r_EiO_O = r_EiO_O[i];
                mainrotor_mechanics.limb_rotating[i].calculated.n_blade_O = n_blade_O[i];
                mainrotor_mechanics.limb_rotating[i].calculated.beta = beta[i];
                mainrotor_mechanics.driver_rotating[i].calculated.r_FiO_O = r_FiO_O[i];
                mainrotor_mechanics.driver_rotating[i].calculated.r_GiO_O = r_GiO_O[i];
                mainrotor_mechanics.driver_rotating[i].calculated.r_HiO_O = r_HiO_O[i];
            }
            Ay_LR_Omega = Helper.Ay_LR(Omega);
            Update_3D_Object_Poses();
        }
        // ##################################################################################




        // ##################################################################################
        // to avoid flickering while reading the values from this thread by the main routine two memory blocks are reserved for the result. While one is filled, the other can be read.
        // ##################################################################################
        public void Update_3D_Objects()
        {
            // check at first if 3D geometry is available
            if(rotor_3d_mechanics_geometry_available == true)
            { 
                // ##################################################################################
                // apply position and orientation to 3D-objects
                // ##################################################################################
                // stationary objects (nonrotating)
                int ab_inverted = ab == 0 ? 1 : 0; // a => memory block 0,  b => memory block 1 
                if (!bank_written[ab_inverted])
                    ab_inverted = ab; // the first poses (e.g. of the reset, on the main thread) are only in the block written last
                if (!bank_written[ab_inverted])
                    return; // no kinematics yet: the parts keep their pose

                swashpalte_stationary.copy(ab_inverted);

                for (int i = 0; i < 3; i++)
                {
                    servoarm_BA[i].copy(ab_inverted);
                    rod_CB[i].copy(ab_inverted);
                }

                // rotating objects
                mechanics_rotating.copy(ab_inverted);
                ball.copy(ab_inverted);
                swashpalte_rotating.copy(ab_inverted);

                for (int i = 0; i < 2; i++)
                {
                    rod_ED[i].copy(ab_inverted);
                    blade[i].copy(ab_inverted);
                }

                for (int i = 0; i < 2; i++)
                {
                    rotation_driver_FG[i].copy(ab_inverted);
                    rotation_driver_GH[i].copy(ab_inverted);
                }
            }
        }
        // ##################################################################################


        #endregion
        // ##################################################################################








        // ############################################################################
        //
        // ############################################################################
        [Serializable]
        public class stru_mainrotor_mechanics
        {
            public stru_state_in state_in { get; set; }
            public stru_state_out state_out { get; set; }
            public int blades_count { get; set; } // [-]
            public Vector3 r_KO_O { get; set; } // [m]
            public stru_limb_stationary[] limb_stationary { get; set; }
            public stru_limb_rotating[] limb_rotating { get; set; }
            public stru_driver_rotating[] driver_rotating { get; set; }

            public stru_mainrotor_mechanics()
            {
                state_in = new stru_state_in();
                state_out = new stru_state_out();
                blades_count = new int();
                r_KO_O = new Vector3();
                limb_stationary = new stru_limb_stationary[3];
                limb_rotating = new stru_limb_rotating[2];
                driver_rotating = new stru_driver_rotating[2];
                for (int i = 0; i < limb_stationary.Count(); i++) limb_stationary[i] = new stru_limb_stationary(); // Initialize array's elements
                for (int i = 0; i < limb_rotating.Count(); i++) limb_rotating[i] = new stru_limb_rotating();  // Initialize array's elements
                for (int i = 0; i < driver_rotating.Count(); i++) driver_rotating[i] = new stru_driver_rotating();  // Initialize array's elements
            }
        }

        [Serializable]
        public class stru_state_in
        {
            public float roll { get; set; } // [rad]    1.) roll --> z --> psi
            public float pitch { get; set; } // [rad]   2.) pitch --> x --> phi
            public float collective { get; set; } // [m]
            public float Omega { get; set; } // [rad]

            public stru_state_in()
            {
                roll = new float();
                pitch = new float();
                collective = new float();
                Omega = new float();
            }
        }

        [Serializable]
        public class stru_state_out
        {
            public float[] beta { get; set; } // [rad]  virtual blades angle

            public stru_state_out()
            {
                beta = new float[10]; // n_c
            }
        }

        [Serializable]
        public class stru_limb_stationary
        {
            public stru_limb_stationary_parameter parameter { get; set; }
            public stru_limb_stationary_calculated calculated { get; set; }

            public stru_limb_stationary()
            {
                parameter = new stru_limb_stationary_parameter();
                calculated = new stru_limb_stationary_calculated();
            }
        }

        [Serializable]
        public class stru_limb_rotating
        {
            public stru_limb_rotating_parameter parameter { get; set; }
            public stru_limb_rotating_calculated calculated { get; set; }

            public stru_limb_rotating()
            {
                parameter = new stru_limb_rotating_parameter();
                calculated = new stru_limb_rotating_calculated();
            }
        }

        [Serializable]
        public class stru_driver_rotating
        {
            public stru_driver_rotating_parameter parameter { get; set; }
            public stru_driver_rotating_calculated calculated { get; set; }

            public stru_driver_rotating()
            {
                parameter = new stru_driver_rotating_parameter();
                calculated = new stru_driver_rotating_calculated();
            }
        }

        [Serializable]
        public class stru_limb_stationary_calculated
        {
            public float sigma_commanded { get; set; } // [rad] servo arm angle (processvalue)
            public float sigma_actual { get; set; }  // [rad] servo arm angle (set-point), differs to sigma_commanded by possible slower motion 
            public Vector3 normal_servo_arm { get; set; } // [m] servo arm at inital position (sigma==0°)
            public Vector3 normal_servo_axis { get; set; } // [m] servo arm roation axis
            public Vector3 normal_servo_top { get; set; } // [m] servo arm normal at inital position (sigma==0°)
            public Vector3 r_CiO_O { get; set; } // [m]
            public Vector3 r_BiO_O { get; set; } // [m]
            public Vector3 rod_normal { get; set; } // [m]

            public stru_limb_stationary_calculated()
            {
                sigma_commanded = new float();
                sigma_actual = new float();
                normal_servo_arm = new Vector3();
                normal_servo_axis = new Vector3();
                normal_servo_top = new Vector3();
                r_CiO_O = new Vector3();
                r_BiO_O = new Vector3();
                rod_normal = new Vector3();

            }
        }

        [Serializable]
        public class stru_limb_rotating_calculated
        {
            public float beta { get; set; } // [rad] blade angle
            public Vector3 n_blade_O { get; set; } // [m] normal vector in blade direction
            public Vector3 r_EiO_O { get; set; } // [m]
            public Vector3 r_DiO_O { get; set; } // [m]

            public stru_limb_rotating_calculated()
            {
                beta = new float();
                n_blade_O = new Vector3();
                r_EiO_O = new Vector3();
                r_DiO_O = new Vector3();
            }
        }

        [Serializable]
        public class stru_driver_rotating_calculated
        {
            public Vector3 r_FiO_O { get; set; } // [m]
            public Vector3 r_GiO_O { get; set; } // [m]
            public Vector3 r_HiO_O { get; set; } // [m]

            public stru_driver_rotating_calculated()
            {
                r_FiO_O = new Vector3();
                r_GiO_O = new Vector3();
                r_HiO_O = new Vector3();
            }
        }





        [Serializable]
        public class stru_limb_stationary_parameter
        {
            public float[] A_OLAi { get; set; } // [] transformation matrix A_OLA of servo axis (z_L is servo-shaft-rotation axis, y_L is servo arm direction)
            public Vector3 r_AiO_O { get; set; } // [m]
            public Vector3 r_BiAi_LAi { get; set; } // [m]
            public Vector3 r_CiK_LK { get; set; } // [m]
            public float l_BiAi { get; set; } // [m]
            public float l_CiBi { get; set; } // [m]

            public stru_limb_stationary_parameter()
            {
                A_OLAi = new float[9];
                r_AiO_O = new Vector3();
                r_BiAi_LAi = new Vector3();
                r_CiK_LK = new Vector3();
                l_BiAi = new float();
                l_CiBi = new float();
            }
        }

        [Serializable]
        public class stru_limb_rotating_parameter
        {
            public Vector3 r_DiJ_LJ { get; set; } // [m]
            public Vector3 r_EiO_O { get; set; } // [m]
            public float l_DiJ { get; set; } // [m]
            public float l_EiDi { get; set; } // [m]
            public float l_EiO { get; set; } // [m]

            public stru_limb_rotating_parameter()
            {
                r_DiJ_LJ = new Vector3();
                r_EiO_O = new Vector3();
                l_DiJ = new float();
                l_EiDi = new float();
                l_EiO = new float();
            }
        }

        [Serializable]
        public class stru_driver_rotating_parameter
        {
            public Vector3 r_FiO_O { get; set; } // [m]
            public float l_GiFi { get; set; } // [m]
            public float l_HiGi { get; set; } // [m]
            public float l_HiJ { get; set; } // [m]

            public stru_driver_rotating_parameter()
            {
                r_FiO_O = new Vector3();
                l_GiFi = new float();
                l_HiGi = new float();
                l_HiJ = new float();
            }
        }
        // ############################################################################








        [Serializable]
        public class stru_gameobject
        {
            public GameObject go { get; set; } 
            public Vector3[] localPosition { get; set; } // [m]
            public Quaternion[] localRotation { get; set; }

            public stru_gameobject()
            {
                go = new GameObject();
                localPosition = new Vector3[2];
                localRotation = new Quaternion[2];
            }
            public void copy(int select_bank)
            {
                go.transform.localPosition = localPosition[select_bank];
                go.transform.localRotation = localRotation[select_bank];
            }
        }

    }
}
// ############################################################################