import { test, expect } from '@playwright/test';

test.describe('LinkedIn AI Growth Agent E2E', () => {
  test('login screen renders and enforces authentication', async ({ page }) => {
    await page.goto('/dashboard');
    await expect(page).toHaveURL(/\/login/);
    await expect(page.getByText('LinkedIn AI Growth Agent')).toBeVisible();
    await expect(page.getByRole('button', { name: /Sign In to Workspace/i })).toBeVisible();
  });

  test('can sign in with seeded credentials and navigate workflow pages', async ({ page }) => {
    await page.goto('/login');
    await page.getByRole('button', { name: /Fill seeded credentials/i }).click();
    await page.getByRole('button', { name: /Sign In to Workspace/i }).click();
    await expect(page).toHaveURL(/\/dashboard/);
    await expect(page.getByText('Growth Command Center')).toBeVisible();

    await page.getByRole('link', { name: 'Pending Approvals' }).click();
    await expect(page).toHaveURL(/\/approvals/);
    await page.getByRole('link', { name: 'AI Content Studio' }).click();
    await expect(page).toHaveURL(/\/studio/);
  });
});
