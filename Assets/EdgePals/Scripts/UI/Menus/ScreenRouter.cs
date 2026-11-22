using System;
using System.Collections.Generic;
using EdgePals.Utilities;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EdgePals.UI
{
    /// <summary>
    /// The menu's navigation (P10): a stack of <see cref="MenuScreen"/>s. Push opens a screen
    /// (hiding the one below unless the new one is a popup), Pop goes back, Home returns to the
    /// first screen. Back - the on-screen button, Escape, or the Android Back key (which the
    /// Input System reports as Escape) - asks the top screen first, then pops, and on the home
    /// screen asks whether to leave the game. No scene loads for panels.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ScreenRouter : MonoBehaviour
    {
        [Tooltip("Every screen and popup in this menu.")]
        [SerializeField]
        private MenuScreen[] screens = new MenuScreen[0];

        [Tooltip("The first screen; Back here asks to quit.")]
        [SerializeField]
        private string homeScreen = "main";

        private readonly List<MenuScreen> _stack = new List<MenuScreen>(8);

        public MenuContext Context { get; private set; }

        public MenuScreen Top => _stack.Count > 0 ? _stack[_stack.Count - 1] : null;

        public int Depth => _stack.Count;

        /// <summary>Raised with the new top screen after every navigation.</summary>
        public event Action<MenuScreen> Navigated;

        public void EditorSetup(MenuScreen[] all, string home)
        {
            screens = all;
            homeScreen = home;
        }

        public void Initialize(MenuContext context)
        {
            Context = context;
            for (int i = 0; i < screens.Length; i++)
            {
                if (screens[i] == null)
                {
                    continue;
                }

                screens[i].Attach(this);
                screens[i].gameObject.SetActive(false);
            }

            _stack.Clear();
            Push(homeScreen);
        }

        public MenuScreen Find(string id)
        {
            for (int i = 0; i < screens.Length; i++)
            {
                if (screens[i] != null && screens[i].ScreenId == id)
                {
                    return screens[i];
                }
            }

            return null;
        }

        public T Find<T>() where T : MenuScreen
        {
            for (int i = 0; i < screens.Length; i++)
            {
                if (screens[i] is T screen)
                {
                    return screen;
                }
            }

            return null;
        }

        public bool Push(string id, object argument = null)
        {
            MenuScreen next = Find(id);
            if (next == null)
            {
                GameLog.Warning("Menu: no screen '" + id + "'.");
                return false;
            }

            MenuScreen top = Top;
            if (top != null && !next.IsPopup)
            {
                top.Hide();
            }

            _stack.Add(next);
            next.Show(argument);
            Navigated?.Invoke(next);
            return true;
        }

        /// <summary>Closes the top screen, showing the one under it again.</summary>
        public void Pop()
        {
            if (_stack.Count <= 1)
            {
                return;
            }

            MenuScreen closing = Top;
            _stack.RemoveAt(_stack.Count - 1);
            closing.Hide();

            MenuScreen top = Top;
            if (!top.gameObject.activeSelf)
            {
                top.gameObject.SetActive(true);
            }

            top.Resume();
            Navigated?.Invoke(top);
        }

        /// <summary>Swaps the top screen for another (e.g. the parent gate for the parent area).</summary>
        public bool Replace(string id, object argument = null)
        {
            if (_stack.Count > 1)
            {
                MenuScreen closing = Top;
                _stack.RemoveAt(_stack.Count - 1);
                closing.Hide();
            }

            return Push(id, argument);
        }

        /// <summary>Back to the first screen.</summary>
        public void Home()
        {
            while (_stack.Count > 1)
            {
                Pop();
            }
        }

        /// <summary>The back button / Android Back.</summary>
        public void Back()
        {
            MenuScreen top = Top;
            if (top == null || top.OnBack())
            {
                return;
            }

            if (_stack.Count > 1)
            {
                Pop();
                return;
            }

            Push("confirm", new ConfirmRequest("menu.quit.ask", Context != null && Context.Menu != null ? Context.Menu.cross : null,
                Application.Quit));
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                Back();
            }
        }
    }
}
