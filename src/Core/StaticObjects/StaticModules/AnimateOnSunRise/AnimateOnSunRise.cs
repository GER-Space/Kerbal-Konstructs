using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using KerbalKonstructs.Core;

namespace KerbalKonstructs
{ 
    class AnimateOnSunRise : StaticModule
    {

        // Public .cfg fields
        public string animationName = "unset";
        public string reverseAnimation = "false";
        public string timeWarpAnimation = "true";
        // Very unused :
        public string delayLowTimeWarp = "2";
        public string delayHighTimeWarp = "0.1";


        private bool isActive = false;
        private bool shouldBeActive = false;

        private bool isRunning = false;
        // switched off while an animation was running
        private bool wasInterrupted = false;
        // so fast that it isn't seen
        private const float instantRate = 1000f;
        private bool isInitialized = false;

        private bool revAnimation = false;
        private bool warpAnimation = true;


        private Animation animationComponent;
        private AnimationState targetAnimation;


        private float animLength;
        private float animationSpeed;

        private void Initialize()
        {
            if (isInitialized)
            {
                return;
            }

            isInitialized = true;

            foreach (Animation anim in staticInstance.mesh.GetComponentsInChildren<Animation>(true))
            {
                if (anim[animationName] != null)
                {
                    targetAnimation = anim[animationName];
                    animationComponent = anim;
                    
                    break;
                }
            }
            if (targetAnimation == null)
            {
                foreach (Animation anim in staticInstance.mesh.GetComponents<Animation>())
                {
                    if (anim[animationName] != null)
                    {
                        animationComponent = anim;
                        targetAnimation = anim[animationName];
                        break;
                    }
                }
            }
            if (targetAnimation == null)
            {
                Log.UserError("AnimateOnSunRise: no anim found: \"" + animationName + "\", on: " + staticInstance.model.name);
                GameObject.DestroyImmediate(this);
                return;
            }

            // clip length in animation time (used for positioning via .time)
            animLength = targetAnimation.length;
            animationSpeed = targetAnimation.speed;

            revAnimation = bool.Parse(reverseAnimation);
            warpAnimation = bool.Parse(timeWarpAnimation);

            StartCoroutine(PlayAnimation(false, instantRate));

            SetupCenter();

        }

        /// <summary>
        /// Real time in seconds the animation needs to play once at its configured speed
        /// </summary>
        private float GetRealTimeLength()
        {
            if (animationSpeed != 0f)
            {
                return animLength / Math.Abs(animationSpeed);
            }
            return animLength;
        }

        internal void SetupCenter()
        {

            if (staticInstance.groupCenter.gameObject.GetComponent<OnSunRiseMaster>() != null)
            {
                // Allready setup
                return;
            }

            OnSunRiseMaster master = staticInstance.groupCenter.gameObject.AddComponent<OnSunRiseMaster>();
            master.center = staticInstance.groupCenter;


        }


        public void Update()
        {
            if (!isInitialized)
            {
                Initialize();
            }

            if (isRunning)
            {
                // wait until the running animation has finished
                return;
            }

            if (wasInterrupted)
            {
                wasInterrupted = false;
                StartCoroutine(PlayAnimation(shouldBeActive, instantRate));
                return;
            }

            if (isActive != shouldBeActive)
            {
                StartCoroutine(PlayAnimation(shouldBeActive, warpAnimation ? TimeWarp.CurrentRate : 1f));
            }
        }



        internal void OnSunriseActivate()
        {
            //Log.Normal("Called");
            shouldBeActive = true;
        }


        internal void OnSunriseDeActivate()
        {
            //Log.Normal("Called");
            shouldBeActive = false;
        }


        /// <summary>
        /// The group is switched off (out of range, scene change): Unity ends the coroutine of a running animation
        /// without its last lines. It is caught up on when the static is back (Update).
        /// </summary>
        private void OnDisable()
        {
            if (isRunning)
            {
                StopAllCoroutines();
                isRunning = false;
                wasInterrupted = true;
            }
        }


        /// <summary>
        /// Plays the animation to the lights' on or off state, rate times as fast as configured
        /// </summary>
        private IEnumerator PlayAnimation(bool active, float rate)
        {
            isRunning = true;
            isActive = active;

            // forwards switches on, unless the animation is reversed
            bool forward = (active != revAnimation);
            targetAnimation.speed = (forward ? animationSpeed : -animationSpeed) * rate;
            targetAnimation.time = forward ? 0 : animLength;

            animationComponent.Play(animationName);
            yield return new WaitForSeconds(GetRealTimeLength() / rate);
            isRunning = false;
        }

    }
}
