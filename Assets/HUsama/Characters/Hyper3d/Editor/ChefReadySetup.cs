using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using System.Linq;
[InitializeOnLoad]
public static class ChefReadySetup {
 const string P="Assets/HUsama/Characters/Hyper3d/";
 const string Version="ChefVisualV2";
 static ChefReadySetup(){EditorApplication.delayCall += Auto;}
 static void Auto(){var model=AssetDatabase.LoadAssetAtPath<GameObject>(P+"base.fbx"); if(model && !AssetDatabase.GetLabels(model).Contains(Version)) Build();}
 [MenuItem("Tools/Chef/Build Ready Prefab")]
 public static void Build(){BuildInternal(false);}
 [MenuItem("Tools/Chef/Use Diffuse Lit Alternative")]
 public static void Lit(){BuildInternal(true);}
 static void BuildInternal(bool lit){
 var model=AssetDatabase.LoadAssetAtPath<GameObject>(P+"base.fbx");
 var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(P+(lit?"texture_diffuse_00.png":"shaded_00.png"));
 if(!model || !tex){Debug.LogError("Chef source missing");return;}
 var rp=GraphicsSettings.currentRenderPipeline;
 bool hd=rp!=null && rp.GetType().Name.Contains("HDRender");
 var shader=Shader.Find(rp==null?(lit?"Standard":"Unlit/Texture"):hd?(lit?"HDRP/Lit":"HDRP/Unlit"):(lit?"Universal Render Pipeline/Lit":"Universal Render Pipeline/Unlit"));
 if(!shader){Debug.LogError("Chef shader missing");return;}
 var mat=AssetDatabase.LoadAssetAtPath<Material>(P+"Chef_Material.mat");
 var fresh=new Material(shader);
 foreach(var k in new[]{"_BaseMap","_MainTex","_BaseColorMap","_UnlitColorMap"}) if(fresh.HasProperty(k))fresh.SetTexture(k,tex);
 foreach(var k in new[]{"_BaseColor","_Color","_UnlitColor"}) if(fresh.HasProperty(k))fresh.SetColor(k,Color.white);
 foreach(var k in new[]{"_Smoothness","_Glossiness","_Metallic"}) if(fresh.HasProperty(k))fresh.SetFloat(k,0f);
 if(!mat){mat=fresh;AssetDatabase.CreateAsset(mat,P+"Chef_Material.mat");}else{EditorUtility.CopySerialized(fresh,mat);Object.DestroyImmediate(fresh);}
 EditorUtility.SetDirty(mat);
 var root=new GameObject("FemaleChef");
 var instance=(GameObject)PrefabUtility.InstantiatePrefab(model);instance.transform.SetParent(root.transform,false);
 foreach(var r in instance.GetComponentsInChildren<Renderer>(true))r.sharedMaterials=Enumerable.Repeat(mat,r.sharedMaterials.Length).ToArray();
 PrefabUtility.SaveAsPrefabAsset(root,P+"FemaleChef.prefab");Object.DestroyImmediate(root);
 AssetDatabase.SetLabels(model,AssetDatabase.GetLabels(model).Concat(new[]{Version}).Distinct().ToArray());AssetDatabase.SaveAssets();
 }
 [MenuItem("Tools/Chef/Remove Old Duplicate Files")]
 public static void Cleanup(){if(!EditorUtility.DisplayDialog("Chef cleanup","Delete old duplicate models and unused maps from Hyper3d? Existing references to those assets may break. Back up first.","Delete","Cancel"))return;
 foreach(var n in new[]{"base.obj","base_basic_pbr.fbx","base_basic_shaded.fbx","texture_normal_00.png","texture_metallic_00.png","texture_pbr_00.png","texture_roughness_00.png","Chef_MetallicSmoothness.png"}) if(AssetDatabase.LoadMainAssetAtPath(P+n))AssetDatabase.DeleteAsset(P+n);AssetDatabase.SaveAssets();}
}