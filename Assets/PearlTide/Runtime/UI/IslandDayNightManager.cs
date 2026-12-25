using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlTide.Presentation
{
     [ExecuteAlways]
     public sealed class IslandDayNightManager : MonoBehaviour, IIslandDayNightController
     {
          [Header("Time")]
          [Range(0f, 24f)]
          public float hour = 9f;

          [Min(1f)]
          public float realMinutesPerDay = 20f;

          public bool advanceTime = true;

          [Range(0f, 360f)]
          public float sunDirection = 30f;

          [Range(1f, 89f)]
          public float noonSunElevation = 48f;

          [Header("Sun / Moon Lights")]
          [Tooltip("Assign a Directional Light for the sun.")]
          public Light sunLight;

          [Tooltip("Assign a different Directional Light for the moon.")]
          public Light moonLight;

          [Tooltip("If enabled, the moon is opposite the sun.")]
          public bool moonOppositeSun = true;

          [Range(0f, 360f)]
          public float moonDirectionOffset = 180f;

          [Range(1f, 89f)]
          public float moonMaximumElevation = 48f;

          [Header("Skybox")]
          public Material skyMaterial;

          [Min(0f)]
          public float skyExposure = 1f;

          [HideInInspector]
          public float skyRotation;

          [Header("Lighting")]
          [Min(0f)]
          public float daylightIntensity = 1.35f;

          [Min(0f)]
          public float moonlightIntensity = 0.65f;

          public Color moonlightColor =
              new Color(0.52f, 0.7f, 1f);

          [Tooltip("Solar elevation where sunlight starts appearing.")]
          [Range(-20f, 0f)]
          public float sunLightStartElevation = -6f;

          [Tooltip("Solar elevation where sunlight reaches its normal strength.")]
          [Range(0f, 20f)]
          public float sunLightFullElevation = 8f;

          [Tooltip("Moon elevation where moonlight starts appearing.")]
          [Range(-20f, 0f)]
          public float moonLightStartElevation = -6f;

          [Tooltip("Moon elevation where moonlight reaches its normal strength.")]
          [Range(0f, 20f)]
          public float moonLightFullElevation = 8f;

          [Min(0f)]
          public float nightAmbientMultiplier = 1.5f;

          [Range(5f, 90f)]
          public float warmLightStartElevation = 60f;

          [Range(0f, 1f)]
          public float noonWarmth = 0.35f;

          [Header("Cool Ambient / Warm Direct Light")]
          [Range(0f, 1f)]
          public float twilightCoolAmbientStrength = 1f;

          [Range(0f, 1f)]
          public float twilightDirectWarmth = 0.9f;

          [Range(0f, 2f)]
          public float lowSunDirectBoost = 0.8f;

          [Range(0f, 30f)]
          public float twilightAmbientEndElevation = 25f;

          public Color twilightAmbientSky = new Color(0.31f, 0.52f, 0.75f);
          public Color twilightAmbientEquator = new Color(0.22f, 0.39f, 0.58f);
          public Color twilightAmbientGround = new Color(0.13f, 0.23f, 0.34f);

          public Gradient sunColorGradient = SunGradient();

          public AnimationCurve ambientIntensityByElevation =
              new AnimationCurve(
                  new Keyframe(-90f, 1f),
                  new Keyframe(-12f, 1f),
                  new Keyframe(-3f, 0.9f),
                  new Keyframe(0f, 0.85f),
                  new Keyframe(12f, 0.9f),
                  new Keyframe(35f, 1f),
                  new Keyframe(90f, 1f)
              );

          public Gradient ambientSkyGradient =
              AmbientGradient(
                  new Color(0.16f, 0.23f, 0.36f),
                  new Color(0.72f, 0.48f, 0.37f),
                  new Color(0.63f, 0.76f, 0.8f)
              );

          public Gradient ambientEquatorGradient =
              AmbientGradient(
                  new Color(0.11f, 0.16f, 0.25f),
                  new Color(0.52f, 0.32f, 0.25f),
                  new Color(0.5f, 0.66f, 0.67f)
              );

          public Gradient ambientGroundGradient =
              AmbientGradient(
                  new Color(0.06f, 0.085f, 0.14f),
                  new Color(0.28f, 0.19f, 0.16f),
                  new Color(0.26f, 0.32f, 0.29f)
              );

          [Header("Water Tint")]
          public Color waterMorningTint =
              new Color(0.88f, 0.94f, 1f, 1f);

          public Color waterNoonTint = Color.white;

          [HideInInspector]
          public Color waterAfternoonTint =
              new Color(1f, 0.96f, 0.88f, 1f);

          [HideInInspector]
          public Color waterSunsetTint =
              new Color(1f, 0.72f, 0.5f, 1f);

          public Color waterNightTint =
              new Color(0.32f, 0.58f, 0.72f, 1f);

          [Header("Water / Sky Synchronization")]
          [Range(-20f, 0f)]
          public float waterDayStartElevation = -12f;

          [Range(0f, 30f)]
          public float waterDayFullElevation = 17f;

          [Range(-20f, 0f)]
          public float twilightStartElevation = -14f;

          [Range(0f, 30f)]
          public float twilightEndElevation = 20f;

          [Range(0f, 2f)]
          public float waterTwilightStrength = 1f;

          private sealed class WaterTarget
          {
               public Renderer renderer;
               public int materialIndex;
               public MaterialPropertyBlock original;
               public MaterialPropertyBlock current;
          }

          private struct LightState
          {
               public Light light;
               public Quaternion rotation;
               public float intensity;
               public Color color;
               public bool enabled;
               public LightShadows shadows;
               public float shadowStrength;
          }

          private readonly List<WaterTarget> waterTargets =
              new List<WaterTarget>();

          private LightState originalSunState;
          private LightState originalMoonState;

          private Light previousSun;
          private Material previousSky;

          private AmbientMode previousAmbientMode;
          private Color previousSkyColor;
          private Color previousEquatorColor;
          private Color previousGroundColor;
          private Color previousFogColor;
          private float previousAmbientIntensity;

          private Vector4 previousWaterLighting;
          private Vector4 previousSunDirection;
          private Vector4 previousMoonDirection;

          private Material sky;
          // Keep the authored cloud motion at the beach's original three-minute day.
          private const float CloudSecondsPerHour = 180f / 24f;
          private int elapsedDays;
          private Vector4 CloudClock(int day) => new Vector4(
               (float)((day * 24.0 + hour - 6.0) * CloudSecondsPerHour), 1f, 0f, 0f);
          private static readonly int CloudClockId = Shader.PropertyToID("_IslandCloudClock");

          private Vector3 currentSunDirection;
          private Vector3 currentMoonDirection;

          private bool active;

          private static readonly int WaterLighting =
              Shader.PropertyToID("_PearlTideDaylight");

          private static readonly int WaterTint =
              Shader.PropertyToID("_TimeOfDayTint");

          private static readonly int GlobalSunDirection =
              Shader.PropertyToID("_PearlTideSunDirection");

          private static readonly int GlobalMoonDirection =
              Shader.PropertyToID("_PearlTideMoonDirection");

          private static readonly int Exposure =
              Shader.PropertyToID("_Exposure");

          private static readonly int SkySunDirection =
              Shader.PropertyToID("_SunDirection");

          public float Hour => hour;
          public Light Sun => sunLight;
          public Light Moon => moonLight;
          IslandClockPause pauseReasons;
          public bool IsPaused => pauseReasons != 0;

          public void SetPaused(bool paused, IslandClockPause reason = IslandClockPause.Manual)
          {
               if (paused) pauseReasons |= reason;
               else pauseReasons &= ~reason;
          }

          public Vector3 SunDirection => currentSunDirection;
          public Vector3 MoonDirection => currentMoonDirection;

          // -----------------------------------------
          // Default gradients
          // -----------------------------------------

          private static Gradient SunGradient()
          {
               var gradient = new Gradient();

               gradient.SetKeys(
                   new[]
                   {
                    new GradientColorKey(
                        new Color(1f, 0.96f, 0.88f), 0f),

                    new GradientColorKey(
                        new Color(1f, 0.75f, 0.49f), 0.65f),

                    new GradientColorKey(
                        new Color(1f, 0.48f, 0.25f), 1f)
                   },
                   new[]
                   {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(1f, 1f)
                   }
               );

               return gradient;
          }

          private static Gradient AmbientGradient(
              Color night,
              Color horizon,
              Color day)
          {
               var gradient = new Gradient();

               gradient.SetKeys(
                   new[]
                   {
                    new GradientColorKey(night, 0f),

                    new GradientColorKey(
                        night,
                        Mathf.InverseLerp(-90f, 90f, -12f)),

                    new GradientColorKey(
                        horizon,
                        Mathf.InverseLerp(-90f, 90f, 0f)),

                    new GradientColorKey(
                        day,
                        Mathf.InverseLerp(-90f, 90f, 35f)),

                    new GradientColorKey(day, 1f)
                   },
                   new[]
                   {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(1f, 1f)
                   }
               );

               return gradient;
          }

          private static float SmoothRange(
              float from,
              float to,
              float value)
          {
               float t = Mathf.InverseLerp(from, to, value);
               return Mathf.SmoothStep(0f, 1f, t);
          }

          // -----------------------------------------
          // Save / restore light state
          // -----------------------------------------

          private static LightState CaptureLight(Light light)
          {
               LightState state = new LightState();

               state.light = light;

               if (light)
               {
                    state.rotation = light.transform.rotation;
                    state.intensity = light.intensity;
                    state.color = light.color;
                    state.enabled = light.enabled;
                    state.shadows = light.shadows;
                    state.shadowStrength = light.shadowStrength;
               }

               return state;
          }

          private static void RestoreLight(LightState state)
          {
               if (!state.light)
                    return;

               state.light.transform.rotation = state.rotation;
               state.light.intensity = state.intensity;
               state.light.color = state.color;
               state.light.enabled = state.enabled;
               state.light.shadows = state.shadows;
               state.light.shadowStrength = state.shadowStrength;
          }

          // -----------------------------------------
          // Open island
          // -----------------------------------------

          internal void Open(Transform environment)
          {
               Clear();

               if (!environment)
                    return;

               previousSun = RenderSettings.sun;
               previousSky = RenderSettings.skybox;

               previousAmbientMode =
                   RenderSettings.ambientMode;

               previousSkyColor =
                   RenderSettings.ambientSkyColor;

               previousEquatorColor =
                   RenderSettings.ambientEquatorColor;

               previousGroundColor =
                   RenderSettings.ambientGroundColor;

               previousAmbientIntensity =
                   RenderSettings.ambientIntensity;

               previousFogColor =
                   RenderSettings.fogColor;

               previousWaterLighting =
                   Shader.GetGlobalVector(WaterLighting);

               previousSunDirection =
                   Shader.GetGlobalVector(GlobalSunDirection);

               previousMoonDirection =
                   Shader.GetGlobalVector(GlobalMoonDirection);

               // Explicit Inspector assignments only.
               // Do not auto-select a random directional light.
               if (sunLight && sunLight.type != LightType.Directional)
               {
                    Debug.LogWarning(
                        "Sun Light must be a Directional Light.",
                        sunLight
                    );
                    sunLight = null;
               }

               if (moonLight && moonLight.type != LightType.Directional)
               {
                    Debug.LogWarning(
                        "Moon Light must be a Directional Light.",
                        moonLight
                    );
                    moonLight = null;
               }

               if (sunLight && moonLight && sunLight == moonLight)
               {
                    Debug.LogError(
                        "Sun Light and Moon Light must be two different lights.",
                        this
                    );
                    return;
               }

               originalSunState = CaptureLight(sunLight);
               originalMoonState = CaptureLight(moonLight);

               active = true;

               FindWater(environment);

               if (sunLight)
               {
                    sunLight.enabled = true;
                    RenderSettings.sun = sunLight;
               }
               else
               {
                    Debug.LogWarning(
                        "Sun Light is not assigned in IslandDayNightManager.",
                        this
                    );
               }

               if (moonLight)
               {
                    moonLight.enabled = true;
               }
               else
               {
                    Debug.LogWarning(
                        "Moon Light is not assigned in IslandDayNightManager.",
                        this
                    );
               }

               var sourceSky = skyMaterial
                   ? skyMaterial
                   : Resources.Load<Material>(
                       "PearlTide/IslandProceduralSky"
                   );

               if (sourceSky)
               {
                    sky = new Material(sourceSky)
                    {
                         name = "Island procedural sky (runtime)"
                    };

                    RenderSettings.skybox = sky;
               }
               else
               {
                    Debug.LogWarning(
                        "Sky material not found. Keeping existing skybox.",
                        this
                    );
               }

               RenderSettings.ambientMode = AmbientMode.Trilight;
               RenderSettings.ambientIntensity = 1f;

               Apply();
          }

          // -----------------------------------------
          // Clock
          // -----------------------------------------

          private void Update()
          {
               if (!active)
                    return;

               if (advanceTime && !IsPaused)
               {
                    float nextHour = hour + Time.deltaTime * 24f /
                        (Mathf.Max(1f, realMinutesPerDay) * 60f);
                    elapsedDays += Mathf.FloorToInt(nextHour / 24f);
                    hour = Mathf.Repeat(nextHour, 24f);
               }

               Apply();
          }

          public void SetHour(float value)
          {
               hour = Mathf.Repeat(value, 24f);

               if (active)
                    Apply();
          }

          // -----------------------------------------
          // Independent orbital directions
          // -----------------------------------------

          private Vector3 CalculateSunDirection()
          {
               float phase =
                   (hour - 12f) * Mathf.PI / 12f;

               float tilt =
                   Mathf.Clamp(noonSunElevation, 1f, 89f) *
                   Mathf.Deg2Rad;

               Vector3 horizontal =
                   Quaternion.Euler(
                       0f,
                       -sunDirection,
                       0f
                   ) * Vector3.back;

               Vector3 noonDirection =
                   horizontal * Mathf.Cos(tilt) +
                   Vector3.up * Mathf.Sin(tilt);

               Vector3 travelDirection =
                   Vector3.Cross(
                       Vector3.up,
                       horizontal
                   ).normalized;

               return (
                   noonDirection * Mathf.Cos(phase) +
                   travelDirection * Mathf.Sin(phase)
               ).normalized;
          }

          private Vector3 CalculateMoonDirection()
          {
               if (moonOppositeSun)
                    return -currentSunDirection;

               float phase =
                   (hour - 12f) * Mathf.PI / 12f +
                   Mathf.PI;

               float tilt =
                   Mathf.Clamp(
                       moonMaximumElevation,
                       1f,
                       89f
                   ) * Mathf.Deg2Rad;

               Vector3 horizontal =
                   Quaternion.Euler(
                       0f,
                       -(sunDirection + moonDirectionOffset - 180f),
                       0f
                   ) * Vector3.back;

               Vector3 noonDirection =
                   horizontal * Mathf.Cos(tilt) +
                   Vector3.up * Mathf.Sin(tilt);

               Vector3 travelDirection =
                   Vector3.Cross(
                       Vector3.up,
                       horizontal
                   ).normalized;

               return (
                   noonDirection * Mathf.Cos(phase) +
                   travelDirection * Mathf.Sin(phase)
               ).normalized;
          }

          private static float ElevationOf(Vector3 direction)
          {
               return Mathf.Asin(
                   Mathf.Clamp(direction.y, -1f, 1f)
               ) * Mathf.Rad2Deg;
          }

          // -----------------------------------------
          // Main update
          // -----------------------------------------

          private void Apply()
          {
               currentSunDirection = CalculateSunDirection();
               currentMoonDirection = CalculateMoonDirection();

               float sunElevation =
                   ElevationOf(currentSunDirection);

               float moonElevation =
                   ElevationOf(currentMoonDirection);

               float sunAltitude = currentSunDirection.y;

               float day =
                   SmoothRange(-0.12f, 0.28f, sunAltitude);

               float noonWarm =
                   SmoothRange(35f, 75f, sunElevation) *
                   Mathf.Clamp01(noonWarmth);

               ApplySunLight(sunElevation, noonWarm);
               ApplyMoonLight(moonElevation);

               ApplyAmbient(sunElevation, noonWarm, day);

               if (sky)
                    ApplySky();

               ApplyWaterLighting(sunElevation);
               ApplyWaterTint(sunElevation);

               // Directions point FROM the surface
               // TOWARD the sun and moon.
               Shader.SetGlobalVector(
                   GlobalSunDirection,
                   new Vector4(
                       currentSunDirection.x,
                       currentSunDirection.y,
                       currentSunDirection.z,
                       0f
                   )
               );

               Shader.SetGlobalVector(
                   GlobalMoonDirection,
                   new Vector4(
                       currentMoonDirection.x,
                       currentMoonDirection.y,
                       currentMoonDirection.z,
                       0f
                   )
               );
          }

          // -----------------------------------------
          // Sun light
          // -----------------------------------------

          private void ApplySunLight(
              float elevation,
              float noonWarm)
          {
               if (!sunLight)
                    return;

               // No switching or Slerp between
               // sun and moon rotations.
               sunLight.transform.rotation =
                   Quaternion.LookRotation(
                       -currentSunDirection,
                       Vector3.up
                   );

               float visibility = SmoothRange(
                   sunLightStartElevation,
                   Mathf.Max(
                       sunLightStartElevation + 0.1f,
                       sunLightFullElevation
                   ),
                   elevation
               );

               float elevationFactor =
                   Mathf.Clamp01(
                       Mathf.Sin(
                           Mathf.Max(0f, elevation) *
                           Mathf.Deg2Rad
                       )
                   );

               // Keep the low sun visible and warm without making noon too bright.
               // The sun still contributes no direct light below the horizon.
               float lowSunFactor = 1f - SmoothRange(2f, 22f, elevation);
               float direct = Mathf.Max(0f, daylightIntensity) *
                   visibility *
                   (0.22f + 0.78f * Mathf.Pow(elevationFactor, 0.55f)) *
                   (1f + lowSunDirectBoost * lowSunFactor);

               sunLight.intensity = elevation > 0f ? direct : 0f;

               float warmth = 1f - SmoothRange(
                   5f,
                   Mathf.Max(5.1f, warmLightStartElevation),
                   elevation);

               Color baseSun = Color.Lerp(
                   sunColorGradient.Evaluate(warmth),
                   new Color(1f, 0.82f, 0.63f),
                   noonWarm);

               float twilightWarmFactor =
                   (1f - SmoothRange(4f, 28f, elevation)) *
                   Mathf.Clamp01(twilightDirectWarmth);

               sunLight.color = Color.Lerp(
                   baseSun,
                   new Color(1f, 0.60f, 0.31f),
                   twilightWarmFactor);
          }

          // -----------------------------------------
          // Moon light
          // -----------------------------------------

          private void ApplyMoonLight(float elevation)
          {
               if (!moonLight)
                    return;

               moonLight.transform.rotation =
                   Quaternion.LookRotation(
                       -currentMoonDirection,
                       Vector3.up
                   );

               float visibility = SmoothRange(
                   moonLightStartElevation,
                   Mathf.Max(
                       moonLightStartElevation + 0.1f,
                       moonLightFullElevation
                   ),
                   elevation
               );

               float elevationFactor =
                   Mathf.Clamp01(
                       Mathf.Sin(
                           Mathf.Max(0f, elevation) *
                           Mathf.Deg2Rad
                       )
                   );

               moonLight.intensity =
                   Mathf.Max(0f, moonlightIntensity) *
                   visibility *
                   Mathf.Pow(elevationFactor, 0.35f);

               moonLight.color = moonlightColor;
          }

          // -----------------------------------------
          // Ambient lighting
          // -----------------------------------------

          private void ApplyAmbient(
              float elevation,
              float noonWarm,
              float day)
          {
               float gradientPosition =
                   Mathf.InverseLerp(
                       -90f,
                       90f,
                       elevation
                   );

               float ambientIntensity =
                   Mathf.Max(
                       0f,
                       ambientIntensityByElevation.Evaluate(
                           elevation
                       )
                   );

               float ambientNight =
                   1f - SmoothRange(
                       -16f,
                       -4f,
                       elevation
                   );

               float ambientBoost =
                   Mathf.Lerp(
                       1f,
                       Mathf.Max(
                           0f,
                           nightAmbientMultiplier
                       ),
                       ambientNight
                   );

               float ambientScale =
                   ambientIntensity * ambientBoost;

               // Ambient is sky fill, not sunlight. Keep it blue during
               // dawn/dusk while the directional sunlight remains golden.
               Color skyAmbient = ambientSkyGradient.Evaluate(gradientPosition);
               Color equatorAmbient = ambientEquatorGradient.Evaluate(gradientPosition);
               Color groundAmbient = ambientGroundGradient.Evaluate(gradientPosition);

               float coolBlend =
                   SmoothRange(-14f, -5f, elevation) *
                   (1f - SmoothRange(5f,
                       Mathf.Max(5.1f, twilightAmbientEndElevation),
                       elevation));
               coolBlend *= Mathf.Clamp01(twilightCoolAmbientStrength);

               skyAmbient = Color.Lerp(skyAmbient, twilightAmbientSky, coolBlend);
               equatorAmbient = Color.Lerp(equatorAmbient, twilightAmbientEquator, coolBlend);
               groundAmbient = Color.Lerp(groundAmbient, twilightAmbientGround, coolBlend);

               // Cool daytime fill keeps shadows blue without crushing detail.
               // Fade it in with the sun so dawn and night keep their own lighting.
               float atelierBlend = SmoothRange(20f, 40f, elevation);
               Color atelierAmbient = new Color(0.32f, 0.43f, 0.52f);
               skyAmbient = Color.Lerp(skyAmbient * ambientScale, atelierAmbient, atelierBlend);
               equatorAmbient = Color.Lerp(equatorAmbient * ambientScale, atelierAmbient, atelierBlend);
               groundAmbient = Color.Lerp(groundAmbient * ambientScale, atelierAmbient, atelierBlend);

               RenderSettings.ambientSkyColor = skyAmbient;
               RenderSettings.ambientEquatorColor = equatorAmbient;
               RenderSettings.ambientGroundColor = groundAmbient;

               RenderSettings.fogColor =
                   Color.Lerp(
                       new Color(0.055f, 0.10f, 0.17f),
                       new Color(0.63f, 0.83f, 0.85f),
                       day
                   );
          }

          // -----------------------------------------
          // Water daylight synchronization
          // -----------------------------------------

          private void ApplyWaterLighting(float elevation)
          {
               float waterDaylight =
                   SmoothRange(
                       waterDayStartElevation,
                       Mathf.Max(
                           waterDayStartElevation + 0.1f,
                           waterDayFullElevation
                       ),
                       elevation
                   );

               float twilightRise =
                   SmoothRange(
                       twilightStartElevation,
                       0f,
                       elevation
                   );

               float twilightFall =
                   1f - SmoothRange(
                       4f,
                       Mathf.Max(
                           4.1f,
                           twilightEndElevation
                       ),
                       elevation
                   );

               float twilight =
                   Mathf.Clamp01(
                       twilightRise *
                       twilightFall *
                       Mathf.Max(
                           0f,
                           waterTwilightStrength
                       )
                   );

               float waterNight =
                   1f - SmoothRange(
                       -16f,
                       -5f,
                       elevation
                   );

               // x = daylight
               // y = active
               // z = twilight
               // w = night
               Shader.SetGlobalVector(
                   WaterLighting,
                   new Vector4(
                       waterDaylight,
                       1f,
                       twilight,
                       waterNight
                   )
               );
          }

          // -----------------------------------------
          // Find water renderers
          // -----------------------------------------

          private void FindWater(Transform environment)
          {
               waterTargets.Clear();

               foreach (
                   var renderer in
                   environment.GetComponentsInChildren<Renderer>(true))
               {
                    var materials = renderer.sharedMaterials;

                    for (int i = 0; i < materials.Length; i++)
                    {
                         var material = materials[i];

                         if (
                             !material ||
                             !material.shader ||
                             material.shader.name !=
                                 "PearlTide/Seaside/Coastal Water" ||
                             !material.HasProperty(WaterTint)
                         )
                         {
                              continue;
                         }

                         var target = new WaterTarget
                         {
                              renderer = renderer,
                              materialIndex = i,
                              original = new MaterialPropertyBlock(),
                              current = new MaterialPropertyBlock()
                         };

                         renderer.GetPropertyBlock(
                             target.original,
                             i
                         );

                         waterTargets.Add(target);
                    }
               }
          }

          // -----------------------------------------
          // Water tint
          // -----------------------------------------

          private Color WaterTintAtElevation(
              float elevation)
          {
               float nightToMorning =
                   SmoothRange(
                       -14f,
                       8f,
                       elevation
                   );

               float morningToNoon =
                   SmoothRange(
                       8f,
                       45f,
                       elevation
                   );

               Color tint =
                   Color.Lerp(
                       waterNightTint,
                       waterMorningTint,
                       nightToMorning
                   );

               tint = Color.Lerp(
                   tint,
                   waterNoonTint,
                   morningToNoon
               );

               return tint;
          }

          private void ApplyWaterTint(float elevation)
          {
               Color color =
                   WaterTintAtElevation(elevation);

               foreach (var target in waterTargets)
               {
                    if (!target.renderer)
                         continue;

                    target.renderer.GetPropertyBlock(
                        target.current,
                        target.materialIndex
                    );

                    target.current.SetColor(
                        WaterTint,
                        color
                    );

                    target.renderer.SetPropertyBlock(
                        target.current,
                        target.materialIndex
                    );
               }
          }

          // -----------------------------------------
          // Skybox
          // -----------------------------------------

          private void ApplySky()
          {
               if (!sky)
                    return;

               Vector3 direction = currentSunDirection;

               if (sky.HasProperty(CloudClockId))
                    sky.SetVector(CloudClockId, CloudClock(elapsedDays));

               sky.SetVector(
                   SkySunDirection,
                   new Vector4(
                       direction.x,
                       direction.y,
                       direction.z,
                       0f
                   )
               );

               sky.SetFloat(
                   Exposure,
                   Mathf.Max(0f, skyExposure)
               );
          }

          // -----------------------------------------
          // Cleanup
          // -----------------------------------------

          internal void Clear()
          {
               if (!active)
                    return;

               active = false;

               RestoreLight(originalSunState);
               RestoreLight(originalMoonState);

               RenderSettings.sun = previousSun;
               RenderSettings.skybox = previousSky;

               RenderSettings.ambientMode =
                   previousAmbientMode;

               RenderSettings.ambientSkyColor =
                   previousSkyColor;

               RenderSettings.ambientEquatorColor =
                   previousEquatorColor;

               RenderSettings.ambientGroundColor =
                   previousGroundColor;

               RenderSettings.ambientIntensity =
                   previousAmbientIntensity;

               RenderSettings.fogColor =
                   previousFogColor;

               Shader.SetGlobalVector(
                   WaterLighting,
                   previousWaterLighting
               );

               Shader.SetGlobalVector(
                   GlobalSunDirection,
                   previousSunDirection
               );

               Shader.SetGlobalVector(
                   GlobalMoonDirection,
                   previousMoonDirection
               );

               foreach (var target in waterTargets)
               {
                    if (!target.renderer)
                         continue;

                    target.renderer.SetPropertyBlock(
                        target.original.isEmpty
                            ? null
                            : target.original,
                        target.materialIndex
                    );
               }

               waterTargets.Clear();

               if (sky)
               {
                    if (Application.isPlaying)
                         Destroy(sky);
                    else
                         DestroyImmediate(sky);
               }

               sky = null;

               originalSunState = default;
               originalMoonState = default;
          }

#if UNITY_EDITOR
          // Preview the Inspector hour for this scene's sky without writing into its material asset.
          private static readonly int PreviewClockId = Shader.PropertyToID("_IslandPreviewCloudClock");
          private Vector4 previousPreviewClock;
          private bool previewingCloudClock;

          private void OnEnable()
          {
               RenderPipelineManager.beginContextRendering += BeginCloudPreview;
               RenderPipelineManager.endContextRendering += EndCloudPreview;
          }

          private void BeginCloudPreview(ScriptableRenderContext context, List<Camera> cameras)
          {
               if (Application.isPlaying || !skyMaterial || RenderSettings.skybox != skyMaterial ||
                   gameObject.scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene()) return;
               previousPreviewClock = Shader.GetGlobalVector(PreviewClockId);
               Shader.SetGlobalVector(PreviewClockId, CloudClock(0));
               previewingCloudClock = true;
          }

          private void EndCloudPreview(ScriptableRenderContext context, List<Camera> cameras)
          {
               if (!previewingCloudClock) return;
               Shader.SetGlobalVector(PreviewClockId, previousPreviewClock);
               previewingCloudClock = false;
          }
#endif

          private void OnDisable()
          {
#if UNITY_EDITOR
               RenderPipelineManager.beginContextRendering -= BeginCloudPreview;
               RenderPipelineManager.endContextRendering -= EndCloudPreview;
               if (previewingCloudClock) Shader.SetGlobalVector(PreviewClockId, previousPreviewClock);
               previewingCloudClock = false;
#endif
               Clear();
          }
     }
}
