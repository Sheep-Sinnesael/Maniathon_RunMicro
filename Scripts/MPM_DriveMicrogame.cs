using System;
using System.Resources;
using Mainframe.Scripts.Game;
using UnityEngine;

namespace Microgames.MPM_Drive
{
    public class MPM_DriveMicrogame : Mainframe.Scripts.Microgame.Microgame
    {

        public AudioSource music;
        public Player player;
        public override string GetInstruction()
        {
            return "Drive !";
        }

        public override float GetDuration()
        {
            return 6f;
        }

        public override bool IsFinished()
        {
            return player != null && player.isDead;
        }

        public override bool IsSuccess()
        {
            return player == null || !player.isDead;
        }

        public override void Setup()
        {
            base.Setup();
        }

        public override void Begin()
        {
            base.Begin();
            Game.Input.OnButtonPerformed.AddListener(Onbutton);
            music.Play();
        }

        public override void End()
        {
            base.End();
        }

        public override void Cleanup()
        {
            base.Cleanup();
        }

        private void Update()
        {
            if (Game.Input.GetButtonPressed())
            {
                
            }

            if (Game.Input.GetJoystick().y > 0.5)
            {
                
            }
        }

        void Onbutton(bool buttonPressed)
        {

        }
    }
}