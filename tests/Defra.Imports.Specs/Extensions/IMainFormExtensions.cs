namespace Defra.Imports.Specs.Extensions
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;
    using Microsoft.Playwright;
    using PowerPlaywright.Framework.Controls.Pcf.Classes;
    using PowerPlaywright.Framework.Controls.Platform;
    using PowerPlaywright.Framework.Extensions;

    /// <summary>
    /// Extensions to <see cref="IMainForm"/>.
    /// </summary>
    public static class IMainFormExtensions
    {
        /// <summary>
        /// Gets the form ID for the entity record page.
        /// </summary>
        /// <param name="mainForm">The record page.</param>
        /// <returns>A <see cref="Task"/> representing the async operation.</returns>
        public static async Task<Guid> GetFormIdAsync(this IMainForm mainForm)
        {
            var route = await mainForm.Container.Page.Locator("#navigationcontextprovider").GetAttributeAsync("route");

            return Guid.Parse(route.Split('/').Last());
        }

        /// <summary>
        /// Opens a related tab on the form.
        /// </summary>
        /// <param name="mainForm">The main form.</param>
        /// <param name="relatedTabName">The related tab name.</param>
        /// <returns>A <see cref="Task"/> representing an asynchronous operation.</returns>
        public static async Task OpenRelatedTabAsync(this IMainForm mainForm, string relatedTabName)
        {
            // TODO: Move to Power Playwright library.
            await mainForm.Container.Page.WaitForAppIdleAsync();

            await mainForm.Container.GetByRole(AriaRole.Tab, new LocatorGetByRoleOptions { Name = "More Tabs", Exact = true }).ClickAsync();
            await mainForm.Container.Page.WaitForAppIdleAsync();
            await mainForm.Container.Page
                .GetByRole(AriaRole.Menu)
                .GetByRole(AriaRole.Menuitem)
                .Filter(new LocatorFilterOptions
                {
                    Has = mainForm.Container.Page.GetByText(relatedTabName, new PageGetByTextOptions { Exact = true }),
                }).ClickAsync();

            await mainForm.Container.Page.WaitForAppIdleAsync();
        }

        /// <summary>
        /// Opens a form tab that has overflowed into the 'More Tabs' menu, if there is one with the given name.
        /// </summary>
        /// <remarks>
        /// The menu can also contain related table navigation items with the same name, so only form tabs are considered.
        /// </remarks>
        /// <param name="mainForm">The main form.</param>
        /// <param name="tabName">The exact tab name.</param>
        /// <returns>A <see cref="Task{TResult}"/> that resolves to true if the tab was opened; otherwise, false.</returns>
        public static async Task<bool> TryOpenOverflowTabAsync(this IMainForm mainForm, string tabName)
        {
            // TODO: Move to Power Playwright library.
            var page = mainForm.Container.Page;
            await page.WaitForAppIdleAsync();

            await mainForm.Container.GetByRole(AriaRole.Tab, new LocatorGetByRoleOptions { Name = "More Tabs", Exact = true }).ClickAsync();
            await page.WaitForAppIdleAsync();

            var formTab = page
                .GetByRole(AriaRole.Menu)
                .GetByRole(AriaRole.Menuitem)
                .And(page.Locator("[data-id^='tablist-']"))
                .Filter(new LocatorFilterOptions
                {
                    Has = page.GetByText(tabName, new PageGetByTextOptions { Exact = true }),
                });

            if (await formTab.CountAsync() == 0)
            {
                await page.Keyboard.PressAsync("Escape");
                await page.WaitForAppIdleAsync();

                return false;
            }

            await formTab.First.ClickAsync();
            await page.WaitForAppIdleAsync();

            return true;
        }

        /// <summary>
        /// Opens a tab on the form by exact name.
        /// </summary>
        /// <remarks>
        /// This is a workaround until https://github.com/ewingjm/power-playwright/issues/176 is fixed.
        /// The standard <c>OpenTabAsync</c> method uses a locator without <c>Exact = true</c>,
        /// which causes failures when multiple tabs start with the same string.
        /// </remarks>
        /// <param name="mainForm">The main form.</param>
        /// <param name="tabName">The exact tab name.</param>
        /// <returns>A <see cref="Task"/> representing an asynchronous operation.</returns>
        public static async Task OpenTabByExactNameAsync(this IMainForm mainForm, string tabName)
        {
            // TODO: Move to Power Playwright library.
            await mainForm.Container.Page.WaitForAppIdleAsync();

            await mainForm.Container
                .GetByRole(AriaRole.Tab)
                .Filter(new LocatorFilterOptions
                {
                    Has = mainForm.Container.Page.GetByText(tabName, new PageGetByTextOptions { Exact = true }),
                }).ClickAsync();

            await mainForm.Container.Page.WaitForAppIdleAsync();
        }

        /// <summary>
        /// Gets a related grid on the form.
        /// </summary>
        /// <param name="mainForm">The main form.</param>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
        public static async Task<IDataSet<IReadOnlyGrid>> GetRelatedDataSetAsync(this IMainForm mainForm)
        {
            IDataSet<IReadOnlyGrid> dataSet = null;
            bool dataSetVisible = false;
            for (int i = 1; i < 10; i++)
            {
                dataSet = mainForm.GetDataSet<IReadOnlyGrid>(i.ToString());
                dataSetVisible = await dataSet.IsVisibleAsync();

                if (dataSetVisible)
                {
                    break;
                }
            }

            if (!dataSetVisible)
            {
                throw new Exception("No visible related data set found on the form.");
            }

            return dataSet;
        }
    }
}