using Grand_prix_tycoon.Loader;

namespace Grand_prix_tycoon
{
    public partial class App : Application
    {
        private readonly AppInitializer _initializer;

        public App(AppInitializer initializer)
        {
            InitializeComponent();
            _initializer = initializer;
        }

        protected override async void OnStart()
        {
            base.OnStart();
            await _initializer.InitializeAsync();
        }
        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(new MainPage()) { Title = "Grand-prix-tycoon" };
        }
    }
}
