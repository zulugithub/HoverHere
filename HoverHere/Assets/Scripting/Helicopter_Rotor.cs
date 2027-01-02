using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;
using System.IO;
using Common;
using System.Xml;
using System.Xml.Serialization;
using Parameter;
//using Unity.Mathematics;
using UnityEngine.XR;
using UnityEngine.XR.Management;
using System.Text;

namespace Rotor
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
    class Helicopter_Rotor_Visualization_And_Audio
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
        private GameObject rotor_object;

        private Material helicopter_rotor_material;
        private GameObject rotorsystem;
        private MeshRenderer rotor_blades_to_deform_at_low_rpm;
        public GameObject rotordisk;
        public GameObject rotordisk_BEMT;
        public GameObject rotordisk_complex; // new
        private HoverHere.RotorBlur.RotorBlurController rotor_blur_controller; // on "<rotor_name>_Blur" below the selected helicopter
        private List<Material> rotor_blades_material = new List<Material>();

        // audio 
        private AudioSource rotor_audio_source_rotor;
        private AudioSource rotor_audio_source_stall;

        // conical deformation of rotor disc
        private Mesh rotordisk_deforming_mesh;
        private Vector3[] rotordisk_original_vertices, rotordisk_displaced_vertices;
        readonly List<Vector3[]> list__rotordisk_original_vertices = new List<Vector3[]>();
        private float[] rotordisk_radial_distance_to_center;

        // deformation of rotor blades at low rpm
        private  Mesh rotorblades_deforming_mesh;
        private Vector3[] rotorblades_original_vertices, rotorblades_displaced_vertices;
        readonly List<Vector3[]> list__rotorblades_original_vertices = new List<Vector3[]>();
        private float[] rotorblades_radial_distance_to_center;

        // rotor visibility
        //private Material rotordisk_top_material;
        //private Material rotordisk_bottom_material;
        //private int flip_rotordisk_angle = 1;
        private Material rotordisk_complex_material; //new

        //// rotordisk complex material array
        //Mesh SSB_Mesh;
        //Material SSB_Material;
        //Material[] SSB_Materials;
        //private float SSB_BaseOpacity = 1f;
        //const int SSB_Samples = 360;

        private GameObject blade_object;
        //private GameObject rod_C2B2_object;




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
        public void Init_Rotor_Data(bool rotor_disk_complexity, ref Helisimulator.Helicopter_ODE helicopter_ODE, ref GameObject Helicopter_Selected, ref string helicopter_name, NativeRotorGeometry par_rotor, string rotor_name, int helicopter_id)
        {
            // reset first: this object is reused for every helicopter
            Transform rotor_blur_root = Helicopter_Selected.transform.Find(rotor_name + "_Blur");
            rotor_blur_controller = rotor_blur_root != null ? rotor_blur_root.GetComponent<HoverHere.RotorBlur.RotorBlurController>() : null;

            // ##################################################################################
            //
            // ##################################################################################
            if (Helicopter_Selected.transform.Find(rotor_name + "_Model") != null)
            {

                // ##################################################################################
                // Init GameObject
                // ##################################################################################
                rotor_object = Helicopter_Selected.transform.Find(rotor_name + "_Model").gameObject.transform.GetChild(0).gameObject;

                // rotor mechanics
                if (Helicopter_Selected.transform.Find(rotor_name + "_Model").gameObject.transform.childCount > 1)
                {
                    blade_object = Helicopter_Selected.transform.Find(rotor_name + "_Model").gameObject.transform.GetChild(1).gameObject;
                    Vector3 forward = Helper.ConvertRightHandedToLeftHandedVector(new Vector3(1, 0, 0));
                    Vector3 upward = Helper.ConvertRightHandedToLeftHandedVector(new Vector3(0, 0.3f, 1));
                    blade_object.transform.localRotation = Quaternion.LookRotation(forward, upward);



                    //rod_C2B2_object = Helicopter_Selected.transform.Find(rotor_name + "_Model").gameObject.transform.GetChild(2).gameObject;
                    //rod_C2B2_object.transform.localPosition = Helper.ConvertRightHandedToLeftHandedVector(new Vector3(0.01703f, -0.165f, -0.034934f));
                    //forward = Helper.ConvertRightHandedToLeftHandedVector(new Vector3(0, 1, 0));
                    //upward = Helper.ConvertRightHandedToLeftHandedVector(new Vector3(-0.01703f, 0, 0.034934f));
                    //rod_C2B2_object.transform.localRotation = Quaternion.LookRotation(forward, upward);
                }
                // ##################################################################################



                // ##################################################################################
                // Init Texture
                // ##################################################################################
                // for EC135 rotor cover, that uses the same map, as the main hull
                // for AH56 Cheyenne tailrotor hub, that uses the same map, as the main hull
                // for AH56 Cheyenne propller hub, that uses the same map, as the main hull
                if (rotor_object.transform.Find("Canopy_A") != null)
                    helicopter_rotor_material = rotor_object.transform.Find("Canopy_A").gameObject.GetComponent<MeshRenderer>().material;
                // ##################################################################################



                // ##################################################################################
                // Init Audio
                // ##################################################################################
                Transform temp;
                temp = Helicopter_Selected.transform.Find("Audio Source " + rotor_name);
                if (temp != null)
                    rotor_audio_source_rotor = temp.gameObject.GetComponent<AudioSource>();
                else
                    rotor_audio_source_rotor = null;

                temp = Helicopter_Selected.transform.Find("Audio Source " + rotor_name + " Stall");
                if (temp != null)
                    rotor_audio_source_stall = temp.gameObject.GetComponent<AudioSource>();
                else
                    rotor_audio_source_stall = null;
                // ##################################################################################



                // ##################################################################################
                // Init rotor-blades visibility 
                // ##################################################################################
                // 1.) Check i.e. "Mainrotor_Model"
                rotor_blades_material.Clear();
                temp = Helicopter_Selected.transform.Find(rotor_name + "_Model/" + helicopter_name + "_" + rotor_name);
                GameObject rotor = null;
                if (temp != null)
                {
                    rotor = Helicopter_Selected.transform.Find(rotor_name + "_Model/" + helicopter_name + "_" + rotor_name).gameObject;
                   //foreach (Transform each_child in temp.gameObject.transform)
                   //{
                   //     foreach (Material material in each_child.GetComponent<MeshRenderer>().materials)
                   //     {
                   //         //UnityEngine.Debug.Log("rotor_Blades (Instance) found. Mame: " + material.name + "         "  + helicopter_name + "_rotor_Blades (Instance)");
                   //         if (material.name == rotor_name + "_Blades (Instance)" || material.name == helicopter_name + "_" + rotor_name + "_Blades (Instance)")
                   //         {
                   //             rotor_blades_material.Add(material);
                   //             rotor_blades_material[rotor_blades_material.Count - 1].ToFadeMode();
                   //             rotor_blades_material[rotor_blades_material.Count - 1].ChangeTransparency(1.0f - helicopter_ODE.par.simulation.graphic_settings.rotor_disk_transparency.val); // alpha setting
                   //             break;
                   //         }
                   //     }
                   //}
                }

                // // 2.) Check if rotor has rotor-servo-swashplate mechanics model and select blades
                // for (int i = 0; i < 6; i++)
                // {
                //     temp = Helicopter_Selected.transform.Find(rotor_name + "_Mechanics_Model/" + helicopter_name + "_" + rotor_name + "_Blade" + i.ToString());
                //     if (temp != null)
                //     {
                //         foreach (Transform each_child in temp.gameObject.transform)
                //         {
                //             foreach (Material material in each_child.GetComponent<MeshRenderer>().materials)
                //             {
                //                  //UnityEngine.Debug.Log("rotor_Blades (Instance) found. Mame: " + material.name + "         "  + helicopter_name + "_rotor_Blades (Instance)");
                //                  if (material.name == rotor_name + "_Blades (Instance)" || 
                //                      material.name == helicopter_name + "_" + rotor_name + "_Blades" ||
                //                      material.name == helicopter_name + "_" + rotor_name + "_Blades (Instance)")
                //                  {
                //                      rotor_blades_material.Add(material);
                //                      rotor_blades_material[rotor_blades_material.Count - 1].ToFadeMode();
                //                      rotor_blades_material[rotor_blades_material.Count - 1].ChangeTransparency(1.0f - helicopter_ODE.par.simulation.graphic_settings.rotor_disk_transparency.val); // alpha setting
                //                      break;
                //                  }
                //             }
                //         }
                //     }
                // }
                // ##################################################################################



                // ##################################################################################
                // Init rotor-disk visibility 
                // ##################################################################################
                //var temp_rotordisk = Helicopter_Selected.transform.Find(rotor_name + "_Disk");
                var temp_rotordisk_complex = Helicopter_Selected.transform.Find(helicopter_name + "_" + rotor_name + "_Blur");

                // the RotorBlurController replaces the old SSB blur disk
                if (rotor_blur_controller != null && temp_rotordisk_complex != null)
                {
                    temp_rotordisk_complex.gameObject.SetActive(false);
                    temp_rotordisk_complex = null;
                }

                //if (temp_rotordisk != null)
                //{
                //    rotordisk = temp_rotordisk.gameObject;
                //    rotordisk.SetActive(!rotor_disk_complexity);
//
                //}
                if (temp_rotordisk_complex != null)
                {
                    rotordisk_complex = temp_rotordisk_complex.gameObject.transform.GetChild(0).gameObject;
                    rotordisk_complex.SetActive(rotor_disk_complexity);
                }


                //if (rotor_disk_complexity == false)
                //{
                    // if (temp_rotordisk != null)
                    // {                        
                    //     rotordisk_top_material = rotordisk.GetComponent<MeshRenderer>().materials[0];
                    //     rotordisk_top_material.ChangeTransparency((1.0f - helicopter_ODE.par.simulation.graphic_settings.rotor_disk_transparency.val));
                    //     rotordisk_bottom_material = rotordisk.GetComponent<MeshRenderer>().materials[1];
                    //     rotordisk_bottom_material.ChangeTransparency((1.0f - helicopter_ODE.par.simulation.graphic_settings.rotor_disk_transparency.val));
                    // }
                //}
                //else
                //{
                    if(temp_rotordisk_complex != null)
                    {
                        var rotordisk_complex_renderer = rotordisk_complex.GetComponent<MeshRenderer>();
                        rotordisk_complex_material = rotordisk_complex_renderer.materials[0];
                        rotordisk_complex_renderer.enabled = false;
                        //rotordisk_complex_material.ChangeTransparency((1.0f - helicopter_ODE.par.simulation.graphic_settings.rotor_disk_transparency.val));
                    }
                //}
                // ##################################################################################



//                 // ##################################################################################
//                 // Init deformation of rotor-disk
//                 // ##################################################################################
//                 //if (rotor_disk_complexity == false)
//                 //{
//                     if (rotordisk != null)
//                     {
//                         rotordisk.transform.localPosition = Helper.ConvertRightHandedToLeftHandedVector(par_rotor.posLH.vect3);

//                         rotordisk_deforming_mesh = rotordisk.GetComponent<MeshFilter>().mesh;

//                         // store the rotordisk verticles-array in a list, but only once at the first call, so they can be reused to reset the rotordisk to the initial deformation
//                         while (helicopter_id >= list__rotordisk_original_vertices.Count)
//                             list__rotordisk_original_vertices.Add(default); // add empty array of Vector3 as list element    

//                         if (list__rotordisk_original_vertices[helicopter_id] == null)
//                             list__rotordisk_original_vertices[helicopter_id] = rotordisk_deforming_mesh.vertices.Deep_Clone();

//                         rotordisk_original_vertices = list__rotordisk_original_vertices[helicopter_id].Deep_Clone();
//                         rotordisk_radial_distance_to_center = new float[rotordisk_original_vertices.Length];
//                         rotordisk_displaced_vertices = new Vector3[rotordisk_original_vertices.Length];
//                         for (int i = 0; i < rotordisk_original_vertices.Length; i++)
//                         {
//                             rotordisk_displaced_vertices[i] = rotordisk_original_vertices[i];
//                             rotordisk_radial_distance_to_center[i] = rotordisk_original_vertices[i].magnitude; // distance to center
//                         }
//                     }
//                 //}
//                 //else
//                 //{
//                     if(rotordisk_complex != null)
//                     {                        
//                         SSB_Mesh = rotordisk_complex.GetComponent<MeshFilter>().mesh;
//                         SSB_Material = rotordisk_complex_material;
//                        /*SSB_BaseOpacity = SSB_Material.HasProperty("_Opacity") ? SSB_Material.GetFloat("_Opacity") : 1f;

//                         if (rotor_name == "Mainrotor")
//                         {
//                             Shader blurShader = Resources.Load<Shader>("SSBRotorBlur");
//                             if (blurShader == null)
//                             {
//                                 Debug.LogError("Could not load the main-rotor blur shader from Resources/SSBRotorBlur.shader.", rotordisk_complex);
//                             }
//                             else
//                             {
//                                 Texture mainTexture = SSB_Material.GetTexture("_MainTex");
//                                 Color baseColor = SSB_Material.GetColor("_Color");
//                                 float useColorMap = SSB_Material.GetFloat("_UseColorMap");
//                                 float useOpacityMap = SSB_Material.GetFloat("_UseOpacityMap");
//                                 float metallic = SSB_Material.GetFloat("_Metallic");
//                                 float glossiness = SSB_Material.GetFloat("_Glossiness");

//                                 SSB_Material.shader = blurShader;
//                                 SSB_Material.SetTexture("_MainTex", mainTexture);
//                                 SSB_Material.SetColor("_Color", baseColor);
//                                 SSB_Material.SetFloat("_Opacity", SSB_BaseOpacity);
//                                 SSB_Material.SetFloat("_UseColorMap", useColorMap);
//                                 SSB_Material.SetFloat("_UseOpacityMap", useOpacityMap);
//                                 SSB_Material.SetFloat("_Metallic", metallic);
//                                 SSB_Material.SetFloat("_Glossiness", glossiness);
//                             }
//                         }

//                         SSB_Material.enableInstancing = true;
// */
//                         // create array of materials for SSB (SimpleSpinBlur)
//                         SSB_Materials = new Material[SSB_Samples + 1];
//                         for (int i = 0; i <= SSB_Samples; i++)
//                         {
//                            // SSB_Materials[i] = new Material(SSB_Material);
//                             SSB_Materials[i] = SSB_Material;
//                         }
//                     }
//                 //}
//                 // ##################################################################################



                // ##################################################################################
                // Init deformation of rotor-blades  
                // ##################################################################################
                if (rotor != null)
                { 
                    if (rotor.transform.Find("Rotorblades") != null)
                    {
                        rotor_blades_to_deform_at_low_rpm = rotor.transform.Find("Rotorblades").gameObject.GetComponent<MeshRenderer>();// for deformation of blades 

                        rotorblades_deforming_mesh = rotor_blades_to_deform_at_low_rpm.GetComponent<MeshFilter>().mesh;

                        while (helicopter_id >= list__rotorblades_original_vertices.Count)
                            list__rotorblades_original_vertices.Add(default); // fill with empty        

                        if (list__rotorblades_original_vertices[helicopter_id] == null)
                            list__rotorblades_original_vertices[helicopter_id] = rotorblades_deforming_mesh.vertices.Deep_Clone();

                        rotorblades_original_vertices = new Vector3[rotorblades_deforming_mesh.vertices.Length];
                        rotorblades_radial_distance_to_center = new float[rotorblades_original_vertices.Length];
                        rotorblades_displaced_vertices = new Vector3[rotorblades_original_vertices.Length];

                        for (int i = 0; i < rotorblades_deforming_mesh.vertices.Length; i++)
                        {
                            rotorblades_original_vertices[i] = list__rotorblades_original_vertices[helicopter_id][i];
                            rotorblades_displaced_vertices[i] = rotorblades_original_vertices[i];
                            rotorblades_radial_distance_to_center[i] = Mathf.Sqrt(Mathf.Pow(rotorblades_original_vertices[i].x, 2) + Mathf.Pow(rotorblades_original_vertices[i].z, 2)); // distance to center
                        }
                    }
                }
                // ##################################################################################



                // ##################################################################################
                // Init rotation of rotor-blades  
                // ##################################################################################
                rotorsystem = Helicopter_Selected.transform.Find(rotor_name + "_Model").gameObject;

                // Set the position of the coordinate system, that holds the 3d-model of the rotor. The rotation (rpm) is done by rotating this
                // coordiante system around it's orign, but the "localRotation" angle (computation done at "rotate rotor blades") is expressed in unity the helicopters local coordiante system.
                rotorsystem.transform.localPosition = Helper.ConvertRightHandedToLeftHandedVector(par_rotor.posLH.ToVector3());
                // ##################################################################################



                // ##################################################################################
                // BEMT rotor disc
                // ##################################################################################
                if (Helicopter_Selected.transform.Find(rotor_name + "_Disk_BEMT") != null) 
                {
                    rotordisk_BEMT = Helicopter_Selected.transform.Find(rotor_name + "_Disk_BEMT").gameObject;
                }
                // ##################################################################################


            }
            else
            {
                rotor_object = null;
            }
                
        }
        // ##################################################################################



        // ##################################################################################
        // change texture
        // ##################################################################################
        public void Update_Rotor_Material(ref Texture canopy_texture)
        {
            if (helicopter_rotor_material != null)
                helicopter_rotor_material.SetTexture("_MainTex", canopy_texture); // Diffuse
        }
        // ##################################################################################



        // ##################################################################################
        // change rotor visibility as a function of rotation velocity
        // ##################################################################################
        public void Update_Rotor_Visiblitiy(bool rotor_disk_complexity, ref Helisimulator.Helicopter_ODE helicopter_ODE, NativeRotorGeometry par_rotor, float Theta_col, ref float omega)
        {
            if (rotor_object != null)
            {
                const float rotational_speed_where_visiblity_is_full_transparent_const = 800.0f; // [rpm]

                float rotational_speed_where_visiblity_is_full_transparent = rotational_speed_where_visiblity_is_full_transparent_const / par_rotor.b; // [rpm]
                float rotor_disk_transparency = (1.0f - helicopter_ODE.par.simulation.graphic_settings.rotor_disk_transparency.val);  // [0...1]
                float normalized_speed_for_rotorvisibility, fade_disk_transparency, fade_blade_transparency;

                // rotor
                normalized_speed_for_rotorvisibility = Mathf.Clamp(Mathf.Abs(omega) / (rotational_speed_where_visiblity_is_full_transparent * Common.Helper.Rpm_to_RadPerSec), 0.00f, 1f);

                fade_disk_transparency = Helper.Step(normalized_speed_for_rotorvisibility, 0.3f, 0, 1.0f, 1);
                //fade_blade_transparency = Helper.Step(normalized_speed_for_rotorvisibility, 0.2f, 1, 1.0f, 1 - helicopter_ODE.par.simulation.graphic_settings.rotor_blade_transparency.val);
                fade_blade_transparency = Helper.Step(normalized_speed_for_rotorvisibility, 0.2f, 1, 1.0f, 0.000000000000000000f);

               // // rotor blades
               // foreach (var rotor_blade_material in rotor_blades_material)
               // {
               //     rotor_blade_material.ChangeTransparency(fade_blade_transparency); // alpha setting
//
               //     // faded or transparent materials are rendered in wrong order, therefore set the material back to opaque, if rotating speed is slow. else the cockpit windows are printed in front of the blades.
               //     if (fade_blade_transparency == 1)
               //         rotor_blade_material.ToOpaqueMode();
               //     else
               //         rotor_blade_material.ToFadeMode();
//
               //     //rotor_blade_material.ToFadeMode(); // Test
               //     //rotor_blade_material.ChangeTransparency(0.1f); // alpha setting // Test
               // }
//
               // // rotor disk
               // if (rotor_disk_complexity == false)
               // {
               //     rotordisk_top_material.ChangeTransparency(rotor_disk_transparency * fade_disk_transparency); // alpha setting
               //     rotordisk_bottom_material.ChangeTransparency(rotor_disk_transparency * fade_disk_transparency); // alpha setting
//
               //     // specular highlight effect of rotor disk (collectiv signal)
               //     flip_rotordisk_angle *= -1;
               //     float _CollectiveSpecular = 0.5f * (flip_rotordisk_angle * Mathf.Abs(Theta_col)) / (par_rotor.K_col.val * Mathf.Deg2Rad); // -0.5...+0.5
               //     rotordisk_top_material.SetFloat("_CollectiveSpecular", _CollectiveSpecular);
               //     rotordisk_bottom_material.SetFloat("_CollectiveSpecular", _CollectiveSpecular);
               // }
               // else
               // { 
               //     // // new complex rotordisk
               //     // if (rotordisk_complex_material != null)
               //     // {
               //     //     rotordisk_complex_material.ChangeTransparency(rotor_disk_transparency * fade_disk_transparency); // alpha setting  }
               //     // }
               // }
            }
        }
        // ##################################################################################



        // ##################################################################################
        // rotor and stall sound 
        // ##################################################################################   [rad/sec]
        public void Update_Rotor_Audio(int mainrotor0_tailrotor1, ref Helisimulator.Helicopter_ODE helicopter_ODE, ref GameObject helicopters_available, NativeRotorGeometry rotor, ref float omega, Vector3 position, Vector3 velocity, float rotor_sound_recorded_rpm, float sound_volume_rotor, float sound_volume_rotor_stall, bool gl_pause_flag)
        {
            if (rotor_object != null)
            {
                // limit sound by master volume settings
                float pause_activated_reduces_audio_volume = gl_pause_flag ? 0.2f : 1.0f;
                
                // mainrotor sound
                if (rotor_audio_source_rotor != null)
                {
                    float rotation_factor = Mathf.Abs(omega / (rotor_sound_recorded_rpm * 6 * Mathf.Deg2Rad));

                    rotor_audio_source_rotor.pitch = rotation_factor;    

                    // unity's doppler effect sounds weird in build therefore a custum equation is implemented here (doppler effect has to be set to 0 in unity)
                    float velocity_for_doppler_effect = Vector3.Dot(-position.normalized, velocity); // helicopters velocity vector component pointing to camera
                    const float speed_of_sound = 343; // [m / s]
                    rotor_audio_source_rotor.pitch *= (speed_of_sound + 0f) / (speed_of_sound - velocity_for_doppler_effect);

                    rotor_audio_source_rotor.volume = Helper.Step(Mathf.Abs(omega), rotor_sound_recorded_rpm * 6 * Mathf.Deg2Rad * 0.010000000000f, 0, rotor_sound_recorded_rpm * 6 * Mathf.Deg2Rad * 0.600000000000f, rotation_factor);   // reduce at very low rpm the sound volume
                    rotor_audio_source_rotor.volume *= sound_volume_rotor;
                    rotor_audio_source_rotor.volume *= ((float)helicopter_ODE.native_parameters.Values.helicopter.sound_volume / 100f) * pause_activated_reduces_audio_volume * (helicopter_ODE.par.simulation.audio.master_sound_volume.val / 100f);

                    if (mainrotor0_tailrotor1==1) // TODO remove and add parameter to paramter-list
                    {
                        // conical volume control
                        Vector3 audio_cone_direction_motor_L = Helper.ConvertLeftHandedToRightHandedVector(rotor.dirLH.ToVector3()); // in heli's local coordinate system - L, (left handed)        TODO into paramerter
                        var audio_cone_direction_motor_R = helicopters_available.transform.TransformDirection(audio_cone_direction_motor_L); // world coordiante system - R, (left handed)
                        float audio_cone_angle = Vector3.Angle(-helicopters_available.transform.position, audio_cone_direction_motor_R); // [deg] angle between two vector
                        float audio_volume = Helper.Step(audio_cone_angle, 20f, 1.00f, 60f, 0.20f, 120f, 160f, 1.00f); // smooth transition  TODO into paramerter
                        rotor_audio_source_rotor.volume *= audio_volume;
                    }
                }

                //// stall sound
                //if (rotor_audio_source_stall != null)
                //{
                //    rotor_audio_source_stall.pitch = Mathf.Abs(omega / (rotor_sound_recorded_rpm * 6 * Mathf.Deg2Rad));   
                //    rotor_audio_source_stall.volume = Mathf.Abs(omega / (rotor_sound_recorded_rpm * 6 * Mathf.Deg2Rad));  

                //    float T_max = 4.0f * helicopter_ODE.par.transmitter_and_helicopter.helicopter.mass_total.val * 9.81f; // helicopter_ODE.par.scenery.gravity.val; //[N] ???? TODOOOOOO nicht hier T_max
                //    float T_max_transition = T_max * 0.30f; //[N] ????    0.2  ........ 0.8  
                //    rotor_audio_source_stall.volume = Helper.Step(Mathf.Abs(sound_volume_rotor_stall), T_max_transition, 0, T_max_transition * 5.0f, 1) * 0.600000f + // TODO  sound_volume_stall_mr
                //                                      helicopter_ODE.ODEDebug.turbulence_mr * 0.40f;
                //    rotor_audio_source_stall.volume *= (helicopter_ODE.par.transmitter_and_helicopter.helicopter.sound_volume.val / 100f) * pause_activated_reduces_audio_volume * (helicopter_ODE.par.simulation.audio.master_sound_volume.val / 100f);
                //}

            }
        }
        // ##################################################################################



        // ##################################################################################
        // complete rotor rotation (rotor shaft and mechanic with blades, but without rotordisk)
        // ##################################################################################
        public void Update_Rotor_Rotation(NativeRotorGeometry par_rotor, ref float Omega)
        {
            if (rotorsystem != null)
                rotorsystem.transform.localRotation =
                  Quaternion.AngleAxis(Omega * Mathf.Rad2Deg, Helper.ConvertRightHandedToLeftHandedVector(par_rotor.dirLH.ToVector3())) *
                  (Helper.ConvertRightHandedToLeftHandedQuaternion(Helper.S123toQuat(par_rotor.oriLH.ToVector3())));
        }
        // ##################################################################################




        // ##################################################################################
        // pass the rotor state to the RotorBlurController (angles in deg, same tilt convention as the rotor disk below)
        // ##################################################################################
        private void Update_Rotor_Blur_Controller(bool rotor_disk_complexity, int rotor_type, Helisimulator.Helicopter_ODE helicopter_ODE, NativeRotorGeometry par_rotor, float omega, float Omega, float flapping_a_s_LH, float flapping_b_s_LH, float cone_angle)
        {
            if (rotor_blur_controller == null)
                return;

            // blur is part of the "complex rotor disk" graphic setting
            GameObject blur_object = rotor_blur_controller.gameObject;
            if (blur_object.activeSelf != rotor_disk_complexity)
                blur_object.SetActive(rotor_disk_complexity);
            if (!rotor_disk_complexity)
                return;

            // same placement as the rotor model: position and orientation of the rotor axis from the parameters
            blur_object.transform.SetLocalPositionAndRotation(
                Helper.ConvertRightHandedToLeftHandedVector(par_rotor.posLH.ToVector3()),
                Helper.ConvertRightHandedToLeftHandedQuaternion(Helper.S123toQuat(par_rotor.oriLH.ToVector3())));

            // collective pitch, in BEMT mode the mean of the virtual blade angles
            float blade_angle = rotor_type == 0 ? helicopter_ODE.ODEDebug.Theta_col_mr :
                                rotor_type == 1 ? helicopter_ODE.ODEDebug.Theta_col_tr :
                                                  helicopter_ODE.ODEDebug.Theta_col_pr; // [rad]

            rotor_blur_controller.rotor_rotation_angle_phi = Omega * Helper.Rad_to_Deg; // rad
            rotor_blur_controller.rpm = Mathf.Abs(omega) * Helper.RadPerSec_to_Rpm;
            rotor_blur_controller.flap_A_deg = flapping_a_s_LH * Mathf.Rad2Deg;
            rotor_blur_controller.flap_B_deg = flapping_b_s_LH * Mathf.Rad2Deg;
            rotor_blur_controller.cone_angle_deg = cone_angle * Mathf.Rad2Deg;
            rotor_blur_controller.blade_angle_deg = blade_angle * Mathf.Rad2Deg;

            // tuning of this rotor from the helicopter parameters, every frame so that changes in the parameter menu show at once
            stru_visual_effects visual_effects = helicopter_ODE.par.transmitter_and_helicopter.helicopter.visual_effects;
            stru_rotor_blur blur = rotor_type == 0 ? visual_effects.mainrotor_blur :
                                   rotor_type == 1 ? visual_effects.tailrotor_blur :
                                                     visual_effects.propeller_blur;
            rotor_blur_controller.bladeCount = Mathf.Clamp(par_rotor.b, 1, 12);
            rotor_blur_controller.bladeTransparency = blur.blade_transparency.val;
            rotor_blur_controller.bladeSpreadDeg = blur.blade_spread_deg.val;
            rotor_blur_controller.bladeSpreading = blur.blade_spreading.val;
            rotor_blur_controller.bladeSigma = blur.blade_sigma.val;
            rotor_blur_controller.bladeBaseColorOverride = new Color(blur.blade_color.vect3.x, blur.blade_color.vect3.y, blur.blade_color.vect3.z, 1f);
            rotor_blur_controller.hubTransparency = blur.hub_transparency.val;
            rotor_blur_controller.hubSpreadDeg = blur.hub_spread_deg.val;
            rotor_blur_controller.hubSpreading = blur.hub_spreading.val;
            rotor_blur_controller.hubSigma = blur.hub_sigma.val;
            rotor_blur_controller.hubBaseColorOverride = new Color(blur.hub_color.vect3.x, blur.hub_color.vect3.y, blur.hub_color.vect3.z, 1f);
            rotor_blur_controller.rpmFadeStart = blur.rpm_fade_start.val;
            rotor_blur_controller.rpmFadeEnd = blur.rpm_fade_end.val;
            rotor_blur_controller.LowRpmGeometryThreshold = blur.low_rpm_geometry_threshold.val;
            rotor_blur_controller.initialBladeTransparency = blur.initial_blade_transparency.val;
            rotor_blur_controller.initialBladeSpreadDeg = blur.initial_blade_spread_deg.val;
            rotor_blur_controller.initialBladeSpreading = blur.initial_blade_spreading.val;
            rotor_blur_controller.initialBladeSigma = blur.initial_blade_sigma.val;
            rotor_blur_controller.initialHubTransparency = blur.initial_hub_transparency.val;
            rotor_blur_controller.initialHubSpreadDeg = blur.initial_hub_spread_deg.val;
            rotor_blur_controller.initialHubSpreading = blur.initial_hub_spreading.val;
            rotor_blur_controller.initialHubSigma = blur.initial_hub_sigma.val;
            rotor_blur_controller.bladeSpecColorOverride = new Color(blur.blade_spec_color.vect3.x, blur.blade_spec_color.vect3.y, blur.blade_spec_color.vect3.z, 1f);
            rotor_blur_controller.bladeSpecIntensityOverride = blur.blade_spec_intensity.val;
            rotor_blur_controller.bladeSpecSharpnessOverride = blur.blade_spec_sharpness.val;
            rotor_blur_controller.bladeSpecThresholdOverride = blur.blade_spec_threshold.val;
            rotor_blur_controller.bladeSmoothnessOverride = blur.blade_smoothness.val;
            rotor_blur_controller.bladeDiffuseStrengthOverride = blur.blade_diffuse_strength.val;
            rotor_blur_controller.bladeAmbientStrengthOverride = blur.blade_ambient_strength.val;
            rotor_blur_controller.bladeEnvReflectionIntensityOverride = blur.blade_env_reflection_intensity.val;
            rotor_blur_controller.hubMetallicOverride = blur.hub_metallic.val;
            rotor_blur_controller.hubSmoothnessOverride = blur.hub_smoothness.val;
            rotor_blur_controller.hubSpecularHighlights = blur.hub_specular_highlights.val;
            rotor_blur_controller.hubEnvironmentReflections = blur.hub_environment_reflections.val;
            rotor_blur_controller.automaticSpreading = blur.automatic_spreading.val;
        }
        // ##################################################################################



        // ##################################################################################
        // rotor deformation
        // ##################################################################################
        public void Update_Rotor_Deformation(bool rotor_disk_complexity, int rotor_type, ref Helisimulator.Helicopter_ODE helicopter_ODE, NativeRotorGeometry par_rotor, float flapping_a_s_LH, float flapping_b_s_LH, float omega, float Omega, float Theta_col, Camera camera)
        {
            if (rotor_object != null)
            {
                
                // ##################################################################################
                // cone angle
                // ##################################################################################
                float cone_angle;
                const float deformation_velocity = 150; // [rpm] below this rotational velocity deformation (due to gravity and missing centrifugal force) will increase
                stru_visual_effects deformation = helicopter_ODE.par.transmitter_and_helicopter.helicopter.visual_effects;
                (float idle_deformation, float running_deformation, float thrust) = rotor_type switch
                {
                    0 => (deformation.mainrotor_idle_deformation.val, deformation.mainrotor_running_deformation.val, helicopter_ODE.thrust_mr_for_rotordisc_conical_deformation),
                    1 => (deformation.tailrotor_idle_deformation.val, deformation.tailrotor_running_deformation.val, helicopter_ODE.thrust_tr_for_rotordisc_conical_deformation),
                    _ => (deformation.propeller_idle_deformation.val, deformation.propeller_running_deformation.val, helicopter_ODE.thrust_pr_for_rotordisc_conical_deformation),
                };
                if (Mathf.Abs(omega) * Helper.RadPerSec_to_Rpm > deformation_velocity)
                {
                    // rotorblades elastic deformation due to rotor load/thrust 
                    cone_angle = thrust * running_deformation * Mathf.Deg2Rad; // [rad]
                }
                else
                {
                    if (Mathf.Abs(omega) < 0.1f)
                        omega = 0;

                    // rotorblades elastic deformation at low rpm speed
                    float deformation_rad = idle_deformation * Mathf.Deg2Rad; // 
                    // y = ( ( y2 -  y1    ) / ( x2  - x1 ) ) * ( x - x1 ) + y1
                    // y = ( ( 0  -  angle ) / ( rpm -  0 ) ) * ( x -  0 ) + angle 
                    cone_angle = -((-deformation_rad / deformation_velocity) * (Mathf.Abs(omega) * Helper.RadPerSec_to_Rpm) + deformation_rad); // [rad] 
                }

                Update_Rotor_Blur_Controller(rotor_disk_complexity, rotor_type, helicopter_ODE, par_rotor, omega, Omega, flapping_a_s_LH, flapping_b_s_LH, cone_angle);
                // ##################################################################################



                // ##################################################################################
                // rotor disk: conical elastic deformation and tilting of rotor-disk due to rotor load/thrust
                // ##################################################################################
                if (rotordisk != null)
                {
                    rotordisk.SetActive(!rotor_disk_complexity);
                }
                if ( rotordisk_complex!= null)
                {
                    rotordisk_complex.SetActive(rotor_disk_complexity);
                }

                if (rotor_disk_complexity == false)
                {
                    if (rotordisk != null)
                    {
                        for (int i = 0; i < rotordisk_displaced_vertices.Length; i++)
                            rotordisk_displaced_vertices[i].y = rotordisk_original_vertices[i].y + rotordisk_radial_distance_to_center[i] * (cone_angle); // small angle approximation: removes Tan(cone_angle) --> cone_angle

                        rotordisk_deforming_mesh.vertices = rotordisk_displaced_vertices;
                        //rotordisk_deforming_mesh.RecalculateNormals();

                        // tilting due to flapping of rotor disk
                        Quaternion rotor_axis_orientation = Helper.ConvertRightHandedToLeftHandedQuaternion(Helper.S123toQuat(par_rotor.oriLH.ToVector3()));
                        rotordisk.transform.localRotation =
                            Quaternion.Euler(-flapping_b_s_LH * Mathf.Rad2Deg, 0f, flapping_a_s_LH * Mathf.Rad2Deg) *
                            rotor_axis_orientation; // Unity uses left handed Euler rotation, space fixed = extrinsic S312 (= intrinsic = body fixed B213)  
                    }
                }
                else
                {
                    if (rotordisk_complex != null)
                    {
                        //SSB_Material.ChangeTransparency(0f);

                        // //////////////////////////////////////////////////////////////////////////
                        // // at flat camera_angles decrease transparency
                        // //////////////////////////////////////////////////////////////////////////
                        // // https://mathinsight.org/distance_point_plane
                        // Vector3 v = (camera.transform.position - rotordisk.transform.position);
                        // float d = Vector3.Dot(v, Quaternion.Euler(-flapping_b_s_LH * Mathf.Rad2Deg, 0f, flapping_a_s_LH * Mathf.Rad2Deg) * rotordisk.transform.up); // [distance camera position to rotor's plane] 
                        // float a = (camera.transform.position - rotordisk.transform.position).magnitude; // [m] camera to rotor
                        // float alpha_by_camera_angle = Mathf.Abs(Mathf.Asin(d / a) / (Mathf.PI / 2)); // [0...1] camera_angle 

                        // alpha_by_camera_angle = Helper.Step(alpha_by_camera_angle, 0.0f, 0.9f, 0.02f, 1.0f);
                        // //print("d: " + d + " camera_angle: " + camera_angle);
                        // //////////////////////////////////////////////////////////////////////////
                     
                        // if rpm is very low, hide rotor
                        const float rotational_speed_where_visiblity_is_full_transparent_const = 550.0f; // [rpm]
                        float rotational_speed_where_visiblity_is_full_transparent = rotational_speed_where_visiblity_is_full_transparent_const / par_rotor.b; // [rpm]
                        float normalized_speed_for_rotorvisibility = Mathf.Clamp(Mathf.Abs(omega) / (rotational_speed_where_visiblity_is_full_transparent * Common.Helper.Rpm_to_RadPerSec), 0.00f, 1f);
                        float fade_disk_transparency = Helper.Step(normalized_speed_for_rotorvisibility, 0.6f, 0, 1.0f, 1);

                        // 
                        float alpha_offset = (helicopter_ODE.par.simulation.graphic_settings.rotor_disk_transparency.val - 0.92f ) + 0.00500000000000f;
                        float rpm_offset = -Omega / 10.0000000000000f; //

                        // tailrotor should have rotation offset (important for tandem rotors)
                        if ((rotor_type > 0) && (helicopter_ODE.native_parameters.Values.helicopter.rotor_systems_configuration == 1))
                            rpm_offset += Mathf.PI * 0.5f;

                        rotordisk_complex.transform.parent.localRotation = Helper.ConvertRightHandedToLeftHandedQuaternion(Helper.S123toQuat(par_rotor.oriLH.ToVector3()));
                        rotordisk_complex.transform.parent.localPosition = Helper.ConvertRightHandedToLeftHandedVector(par_rotor.posLH.ToVector3());

//                         // tune values with parameter (the old visual_effects.<rotor>_blur_rpm_factor/_n_blades/_transparency, replaced by visual_effects.<rotor>_blur)
//                         float blur_rpm_factor = 1, blur_transparency = 1, blur_n_blades = 180;

//                         // 
//                         if (XRSettings.enabled)
//                         {
//                             blur_n_blades /= 2.0f;
//                             blur_transparency *= 1.6f; // [-]
//                         }

//                         //if blur_n_blades is smaller than 360, than increase the transparency
//                         //blur_transparency *= (SSB_Samples / (float)blur_n_blades); // [-]

//                         // blade transparency changes over one rotation to mimic single blured blades
//                         float alpha_amplitude = Helper.Step(Mathf.Abs(omega * Helper.RadPerSec_to_Rpm), 800 * blur_rpm_factor, 1, 1200 * blur_rpm_factor, 0); // depends on rpm  --> transparency between blades
//                         float alpha_pow = Helper.Step(Mathf.Abs(omega * Helper.RadPerSec_to_Rpm), 400 * blur_rpm_factor, 20, 1200 * blur_rpm_factor, 4)/ par_rotor.b.val; // depends on rpm  --> how sharp the blade blur seams

//                         // calculate and create maximum 360 blades 
//                         float random_phi = UnityEngine.Random.Range(-(Mathf.PI * 4.0f) / blur_n_blades, (Mathf.PI * 4.0f) / blur_n_blades); // [rad] little variation of blade angle phi to try to break repeating pattern of n_blades
//                         const float blur_sample_opacity_scale = 0.01f;
//                         const float mainrotor_sample_opacity = 0.015f;
//                         for (int i = 0; i < blur_n_blades; i++)
//                         {  /*  
// #if UNITY_EDITOR
//                             SSB_Materials[i].SetFloat("_Metallic", SSB_Material.GetFloat("_Metallic"));
//                             SSB_Materials[i].SetFloat("_Glossiness", SSB_Material.GetFloat("_Glossiness"));
// #endif
//                             // calculate transparency's alpha value for each blade
//                             float alpha = ((1 - alpha_by_camera_angle) * (10.00000000000f / (float)blur_n_blades) +
//                                 Mathf.Abs((2.00000000f / (float)blur_n_blades) + alpha_offset) *   
//                                 (Mathf.Pow(Mathf.Abs(Mathf.Sin(((float)i / (float)blur_n_blades) * par_rotor.b.val * Mathf.PI + rpm_offset)), alpha_pow) * alpha_amplitude + (1f - alpha_amplitude))) *
//                                 blur_sample_opacity_scale;

//                             float sampleOpacity = alpha * fade_disk_transparency * blur_transparency * SSB_BaseOpacity;
//                             if (rotor_type == 0)
//                                 sampleOpacity = mainrotor_sample_opacity * blur_transparency * SSB_BaseOpacity;
//                             SSB_Materials[i].ChangeTransparency(sampleOpacity);
//  */
//                             float phi = ((float)i / (float)blur_n_blades) * (Mathf.PI * 2.0f); // [rad] rotation around hub
//                             float cyclic_angle = Theta_col * 1.50000000f; // [rad] collectiv signal
//                             cyclic_angle += Mathf.Sin(phi) * flapping_a_s_LH * 1.50000000f; // flapping     angle change occures 90° before flapping, therefore use sin instead of cos
//                             cyclic_angle += Mathf.Cos(phi) * flapping_b_s_LH * 1.50000000f; // flapping
                           
//                             // rotation order
//                             // 5.) flapping_a_s_LH around z
//                             // 4.) -flapping_b_s_LH around x
//                             // 3.) -cyclic_angle around x
//                             // 2.) phi around y
//                             // 1.) cone_angle around z
//                             Quaternion q = rotordisk_complex.transform.parent.rotation * 
//                                            Quaternion.Euler(-flapping_b_s_LH * Mathf.Rad2Deg, 0f, flapping_a_s_LH * Mathf.Rad2Deg) * 
//                                            Quaternion.Euler(-cyclic_angle * Mathf.Rad2Deg, (phi + random_phi) * Mathf.Rad2Deg, 0f) * 
//                                            Quaternion.Euler(0f, 0f, cone_angle * Mathf.Rad2Deg);

//                             // generate mesh
//                             Graphics.DrawMesh(SSB_Mesh, rotordisk_complex.transform.position, q, SSB_Materials[i], 0, null, 0);
//                         }


                    }

                }
                // ##################################################################################



                // ##################################################################################
                // rotor blades: deformation as a function of rotation speed and tilting of rotor-blades 
                // ##################################################################################
                // tilting due to flapping of rotor blades
                // whole rotor is rotated (inclusive hub) in Update_Rotor_Rotation(). Here the rotation of the blades are undone, so that they can be tilted by the 
                // flapping angles relative to the rotor local system LR0. The  rotation has to be then redone again, but around the tilted rotation axis
                if (rotorblades_displaced_vertices != null)
                {
                    Quaternion rotorsystem_inverse = Quaternion.Inverse(Quaternion.AngleAxis(Omega * Mathf.Rad2Deg, Vector3.up));
                    // flapping of rotor disk (TPP = tilted tip-path plane) and thus also the rotor blades
                    Quaternion rotorblades_flapping = Quaternion.Euler(-flapping_b_s_LH * Mathf.Rad2Deg, 0, flapping_a_s_LH * Mathf.Rad2Deg);
                    // rotation around the tilted TPP (tilted tip-path plane) - normal vector
                    Quaternion rotate = (Quaternion.AngleAxis(Omega * Mathf.Rad2Deg, rotorsystem_inverse * rotorblades_flapping * Vector3.up));

                    Quaternion all_tranforms = rotate * rotorsystem_inverse * rotorblades_flapping; // = 3.) * 2.) * 1.)

                    // deformation and tilting due to flapping

                    for (int i = 0; i < rotorblades_displaced_vertices.Length; i++)
                    {
                        // reset all three vector components
                        rotorblades_displaced_vertices[i] = rotorblades_original_vertices[i];

                        // conical deformation
                        if (Mathf.Abs(omega) * Helper.RadPerSec_to_Rpm < deformation_velocity)
                            rotorblades_displaced_vertices[i].y = rotorblades_original_vertices[i].y + Mathf.Pow(rotorblades_radial_distance_to_center[i], 2.0f) * cone_angle; // small angle approximation: removes Tan(cone_angle) --> cone_angle
                        else
                            rotorblades_displaced_vertices[i].y = rotorblades_original_vertices[i].y + rotorblades_radial_distance_to_center[i] * cone_angle; // small angle approximation: removes Tan(cone_angle) --> cone_angle

                        rotorblades_displaced_vertices[i] = (all_tranforms) * rotorblades_displaced_vertices[i];

                    }
                    rotorblades_deforming_mesh.vertices = rotorblades_displaced_vertices;
                }
                // ##################################################################################


            }
        }
        // ##################################################################################

        #endregion


    }
    // ##################################################################################

}
// ############################################################################