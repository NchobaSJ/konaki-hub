"""Exercise registration and explicit verification with headless Chrome and websockets."""

import asyncio
import base64
import json
import os
import subprocess
import sys
import tempfile
from pathlib import Path
from urllib.parse import urlencode, urlsplit
from urllib.request import urlopen

from websockets import connect

from identity_access import new_account, password, reset_message

from email_verification import FRONTEND, account_state, mail_link, new_email, register, registration, resend, messages, verification_payload


class NavigationInProgress(Exception):
    pass


async def test_workspace(open_page, until, evaluate, command, email, secret):
    await open_page("/login")
    await until("document.querySelector('form button:not([type])')?.disabled === false", "Login did not hydrate")
    await evaluate(f"""
      document.querySelector('input[name=email]').value = {json.dumps(email)};
      document.querySelector('input[name=password]').value = {json.dumps(secret)};
      document.querySelector('form button:not([type])').click();
    """)
    await until("location.pathname === '/dashboard' && document.querySelector('h1')?.textContent.startsWith('Welcome,')",
                "Browser sign-in did not open the personal workspace")
    assert await evaluate("!document.cookie.includes('konaki-access') && !document.cookie.includes('konaki-refresh')")
    await command("Page.reload")
    await until("document.querySelector('h1')?.textContent.startsWith('Welcome,')", "Session did not persist after reload")
    await open_page("/account/profile")
    await until("!!document.querySelector('input[name=firstName]')", "Profile form missing")
    await evaluate("""
      document.querySelector('input[name=firstName]').value = 'Konaki Explorer';
      document.querySelector('main form button').click();
    """)
    await until("document.querySelector('input[name=firstName]')?.defaultValue === 'Konaki Explorer'", "Profile changes were not loaded")
    await open_page("/providers/demo/bluepeak-plumbing")
    await until("document.querySelector('h1')?.textContent === 'BluePeak Plumbing'", "Signed-in demo profile missing")
    for _ in range(6):
        await evaluate("document.querySelector('main button')?.click()")
        if await evaluate("document.querySelector('main dialog')?.open === true"):
            break
        await asyncio.sleep(0.5)
    await until("document.querySelector('main dialog h2')?.textContent === 'Service requests are coming later'",
                "Signed-in demo action did not explain availability")
    await open_page("/account/sessions")
    await until("document.body.innerText.includes('Current device')", "Current device was not listed")
    await open_page("/admin")
    await until("document.querySelector('h1')?.textContent === 'Administration is unavailable'", "Personal account reached administration")
    await evaluate("[...document.querySelectorAll('header button')].find(item => item.textContent === 'Sign out').click()")
    await until("location.pathname === '/'", "Logout did not return to the public site")
    await open_page("/dashboard")
    await until("location.pathname === '/login'", "Anonymous navigation reached the dashboard")
    print("PASS browser login, reload, sessions, administration denial, logout and protected navigation")


async def browser_test(profile, workspace_only=False, pricing_only=False):
    chrome = subprocess.Popen(
        [os.getenv("KONAKI_TEST_CHROME", "google-chrome"), "--headless", "--disable-gpu",
         "--no-first-run", "--remote-debugging-port=0", f"--user-data-dir={profile}", "about:blank"],
        stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
    )
    try:
        for _ in range(300):
            try:
                with open(f"{profile}/DevToolsActivePort", encoding="utf-8") as port_file:
                    port = port_file.readline().strip()
                break
            except FileNotFoundError:
                if chrome.poll() is not None:
                    raise RuntimeError("Chrome stopped before starting DevTools")
                await asyncio.sleep(0.2)
        else:
            raise RuntimeError("Chrome DevTools did not start")

        with urlopen(f"http://127.0.0.1:{port}/json/list") as response:
            tab = next(item for item in json.load(response) if item["type"] == "page")

        async with connect(tab["webSocketDebuggerUrl"]) as socket:
            sequence = 0

            async def command(method, **params):
                nonlocal sequence
                sequence += 1
                await socket.send(json.dumps({"id": sequence, "method": method, "params": params}))
                while True:
                    timeout = 120 if method in ("Page.navigate", "Page.captureScreenshot") else 30
                    reply = json.loads(await asyncio.wait_for(socket.recv(), timeout=timeout))
                    if reply.get("id") == sequence:
                        if "error" in reply:
                            if "context" in reply["error"].get("message", "").lower():
                                raise NavigationInProgress()
                            raise AssertionError(f"Chrome command failed: {method}")
                        return reply["result"]

            async def evaluate(expression):
                result = await command("Runtime.evaluate", expression=expression, returnByValue=True)
                assert "exceptionDetails" not in result, "Browser could not evaluate the test action"
                return result["result"].get("value")

            async def until(expression, description):
                for _ in range(160):
                    try:
                        if await evaluate(expression):
                            return
                    except NavigationInProgress:
                        pass
                    await asyncio.sleep(0.25)
                raise AssertionError(description)

            async def open_page(path):
                await command("Page.navigate", url=FRONTEND + path)

            if pricing_only:
                await open_page("/pricing")
                await until("document.querySelectorAll('main article').length === 3", "Three pricing plans did not render")
                expected = ["Free Forever M0", "Starter M30", "Pro M70"]
                expected_cards = await evaluate("""[...document.querySelectorAll('main article')].map(card =>
                    [card.querySelector('h2').textContent, card.querySelector('p').textContent.split(' /')[0]].join(' '))""")
                assert expected_cards == expected, expected_cards
                for width, height in [(320, 568), (375, 667), (390, 844), (430, 932),
                                      (768, 1024), (1366, 768), (1440, 900), (1920, 1080)]:
                    await command("Emulation.setDeviceMetricsOverride", width=width, height=height,
                                  deviceScaleFactor=1, mobile=False)
                    await until(f"window.innerWidth === {width}", "Requested viewport not applied")
                    assert await evaluate("document.documentElement.scrollWidth <= document.documentElement.clientWidth"), width
                    assert await evaluate("[...document.querySelectorAll('main article a')].every(a => a.getBoundingClientRect().height >= 44)")
                    output = os.getenv("KONAKI_TEST_SCREENSHOTS")
                    if output and width in (390, 1440):
                        folder = Path(output)
                        folder.mkdir(parents=True, exist_ok=True)
                        image = await command("Page.captureScreenshot", format="png")
                        (folder / f"pricing-{width}.png").write_bytes(base64.b64decode(image["data"]))
                await evaluate("document.querySelector('main details summary').focus()")
                await command("Input.dispatchKeyEvent", type="keyDown", key="Enter", code="Enter", windowsVirtualKeyCode=13, nativeVirtualKeyCode=13, text="\r")
                await command("Input.dispatchKeyEvent", type="keyUp", key="Enter", code="Enter", windowsVirtualKeyCode=13, nativeVirtualKeyCode=13)
                await until("document.querySelector('main details').open", "Pricing FAQ did not open from the keyboard")
                print("PASS all three pricing cards, eight requested viewports, touch targets and keyboard FAQ")
                return

            if workspace_only:
                _, email, secret = new_account()
                await test_workspace(open_page, until, evaluate, command, email, secret)
                return

            await open_page("/")
            await until("document.querySelector('h1')?.textContent.includes('Find the right people')", "Landing page missing")

            screenshots = os.getenv("KONAKI_TEST_SCREENSHOTS")
            for width, height in [(320, 568), (375, 667), (390, 844), (430, 932), (768, 1024),
                                  (1366, 768), (1440, 900), (1920, 1080)]:
                await command("Emulation.setDeviceMetricsOverride", width=width, height=height,
                              deviceScaleFactor=1, mobile=False)
                assert await evaluate("document.documentElement.scrollWidth <= document.documentElement.clientWidth")
                if screenshots and width in (390, 1440):
                    await until("[...document.images].filter(img => img.getBoundingClientRect().width > 0 && img.getBoundingClientRect().top < innerHeight).every(img => img.complete && img.naturalWidth > 0)", "Visible marketplace photos did not load")
                    output = Path(screenshots)
                    output.mkdir(parents=True, exist_ok=True)
                    image = await command("Page.captureScreenshot", format="png")
                    (output / f"marketplace-{width}.png").write_bytes(base64.b64decode(image["data"]))
            await open_page("/explore")
            await until("document.querySelectorAll('main article').length === 24", "Demo catalogue is incomplete")
            await open_page("/explore?category=home&district=Berea&price=200&rating=4.8&sort=price-asc")
            await until("document.querySelectorAll('main article').length === 1 && document.body.innerText.includes('BluePeak Plumbing')",
                        "Combined catalogue filters did not produce the expected listing")
            await open_page("/explore?q=Wi-Fi&sort=price-asc")
            await until("document.querySelectorAll('main article').length === 2 && document.querySelector('main article h3')?.textContent === 'MountainTech IT Services'",
                        "Search or sorting failed")
            await open_page("/explore?q=does-not-exist")
            await until("document.body.innerText.includes('No listings match your search')", "Empty search state missing")
            await command("Emulation.setDeviceMetricsOverride", width=390, height=844, deviceScaleFactor=1, mobile=False)
            for _ in range(6):
                await evaluate("[...document.querySelectorAll('main button')].find(node => node.textContent.includes('Filters and sort'))?.click()")
                if await evaluate("document.querySelector('main dialog')?.open === true"):
                    break
                await asyncio.sleep(0.5)
            assert await evaluate("document.querySelector('main dialog')?.open === true")
            await command("Input.dispatchKeyEvent", type="keyDown", key="Escape", code="Escape", windowsVirtualKeyCode=27)
            await until("document.querySelector('main dialog')?.open === false", "Filter drawer did not close with Escape")
            await command("Emulation.clearDeviceMetricsOverride")
            await open_page("/providers/demo/bluepeak-plumbing")
            await until("document.querySelector('h1')?.textContent === 'BluePeak Plumbing'", "Demo profile missing")
            for _ in range(6):
                await evaluate("document.querySelector('main button')?.click()")
                if await evaluate("document.querySelector('main dialog')?.open === true"):
                    break
                await asyncio.sleep(0.5)
            assert await evaluate("document.querySelector('main dialog')?.open === true && document.querySelector('main dialog a')?.href.includes('returnTo=')")
            print("PASS eight marketplace viewports, public catalogue, search, filters, sorting, mobile drawer and anonymous prompt")

            email = new_email()
            fields = registration(email)
            await open_page("/register")
            await until("!!document.querySelector('input[name=password]')", "Registration form missing")
            await until("document.querySelector('form button[type=submit], form button:not([type])')?.disabled === false",
                        "Registration form did not hydrate")
            await evaluate(f"""
              for (const [name, value] of Object.entries({json.dumps(fields)})) {{
                document.querySelector(`input[name=${{name}}]`).value = value;
                if (name === 'password') document.querySelector('input[name=confirmPassword]').value = value;
              }}
            """)
            await evaluate("document.querySelector('form button[type=submit], form button:not([type])').click()")
            await until("document.querySelector('h1')?.textContent === 'Check your email'",
                        "Registration did not reach the email confirmation screen")
            assert await evaluate(f"document.body.innerText.includes({json.dumps(email)})")
            assert await evaluate("document.querySelector('button').textContent.startsWith('Resend in ')")

            sizes = [(320, 568), (375, 667), (390, 844), (430, 932), (768, 1024),
                     (1024, 768), (1366, 768), (1440, 900), (1920, 1080), (568, 320)]
            screenshots = os.getenv("KONAKI_TEST_SCREENSHOTS")

            async def check_layout(state):
                for width, height in sizes:
                    await command("Emulation.setDeviceMetricsOverride", width=width, height=height,
                                  deviceScaleFactor=1, mobile=False)
                    assert await evaluate("""
                      (() => {
                        const card = document.querySelector('main section').getBoundingClientRect();
                        const viewport = document.documentElement.clientWidth;
                        const controls = [...document.querySelectorAll('main button, main a, main input')];
                        return document.documentElement.scrollWidth <= viewport
                          && card.left >= 15
                          && Math.abs(card.left + card.right - viewport) < 2
                          && card.width <= 461
                          && controls.every(control => control.getBoundingClientRect().height >= 44);
                      })()
                    """), f"{state} layout at {width} × {height}"
                    if screenshots and width in (390, 1440):
                        output = Path(screenshots)
                        output.mkdir(parents=True, exist_ok=True)
                        image = await command("Page.captureScreenshot", format="png")
                        (output / f"{state}-{width}.png").write_bytes(base64.b64decode(image["data"]))
                await command("Emulation.clearDeviceMetricsOverride")

            _, link = mail_link(email)
            parameters = urlsplit(link)
            payload = verification_payload(link)
            identifier = payload["userId"]
            verification_path = parameters.path + "?" + parameters.query
            await open_page(verification_path)
            await until("document.querySelector('button')?.textContent === 'Verify Email' && location.search === ''",
                        "Verification form missing or token remained in the URL")
            assert await evaluate("!document.querySelector('main input, main form')")
            assert account_state(identifier) == "false:PendingVerification"
            await check_layout("awaiting")

            await command("Input.dispatchKeyEvent", type="keyDown", key="Tab", code="Tab", windowsVirtualKeyCode=9)
            await command("Input.dispatchKeyEvent", type="keyUp", key="Tab", code="Tab", windowsVirtualKeyCode=9)
            assert await evaluate("document.activeElement?.textContent.trim() === 'Verify Email' && document.activeElement.matches(':focus-visible')")

            await evaluate(f"""
              window.verifyFetch = window.fetch;
              window.verifyCalls = 0;
              window.fetch = (url, init) => {{
                if (url !== '/api/auth/verify-email') return window.verifyFetch(url, init);
                window.verifyCalls += 1;
                const body = JSON.parse(init.body);
                window.correctPayload = body.userId === {json.dumps(identifier)}
                  && body.token === {json.dumps(payload["token"])} && Object.keys(body).length === 2;
                return new Promise((resolve, reject) => {{
                  window.releaseVerification = () => resolve(Response.json({{ message: 'Acknowledged' }}));
                  window.rejectVerification = () => reject(new TypeError('Simulated offline'));
                }});
              }};
              const verifyButton = document.querySelector('main button');
              verifyButton.click();
              verifyButton.click();
            """)
            await until("document.querySelector('main button')?.disabled && document.body.innerText.includes('Verifying email')",
                        "The verification action did not become busy")
            assert await evaluate("window.verifyCalls === 1 && window.correctPayload")
            await check_layout("verifying")
            await evaluate("window.releaseVerification()")
            await until("document.querySelector('h1')?.textContent === 'Verification interrupted'",
                        "A generic success response was treated as activation")
            assert account_state(identifier) == "false:PendingVerification"
            await check_layout("retry")
            await evaluate("document.querySelector('main button').click(); window.rejectVerification()")
            await until("document.querySelector('main button')?.textContent === 'Retry verification'",
                        "Network failure did not provide retry")
            await evaluate("window.fetch = window.verifyFetch; document.querySelector('main button').click()")
            await until("document.querySelector('h1')?.textContent === 'Email verified!'",
                        "Verification request did not display the success state")
            assert await evaluate("document.activeElement === document.querySelector('h1') && !document.querySelector('main form')")
            assert account_state(identifier) == "true:Active"
            await check_layout("verified")

            await open_page(verification_path)
            await until("document.querySelector('main button')?.textContent === 'Verify Email'", "Reopened link missing")
            await evaluate("document.querySelector('main button').click()")
            await until("document.querySelector('h1')?.textContent === 'Email verified!'", "Valid replay failed")

            other_id, _ = register()
            wrong_link = "/verify-email?" + urlencode(dict(payload, userId=other_id))
            for path in (wrong_link, f"/verify-email?userId={identifier}&token=YWJj"):
                await open_page(path)
                await until("document.querySelector('main button')?.textContent === 'Verify Email'",
                            "Verification button missing for a test link")
                await evaluate("document.querySelector('main button').click()")
                await until("document.querySelector('h1')?.textContent === 'Verification link unavailable'",
                            "Rejected verification did not display recovery")
            assert account_state(other_id) == "false:PendingVerification"

            await open_page("/verify-email")
            await until("document.querySelector('main button')?.disabled === false && document.querySelector('h1')?.textContent === 'Verification link unavailable'",
                        "Missing parameters did not lead to recovery")
            await check_layout("recovery")
            unknown = new_email()
            await evaluate(f"""
              const emailInput = document.querySelector('main input');
              Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(emailInput, {json.dumps(unknown)});
              emailInput.dispatchEvent(new Event('input', {{ bubbles: true }}));
              document.querySelector('main button').click();
            """)
            await until("document.querySelector('h1')?.textContent === 'Check your inbox'",
                        "Resend did not show its dedicated acknowledgement")
            assert await evaluate("""document.body.innerText.includes('If an eligible account exists, a verification email will be sent.')
                && /Resend available in 0[01]:[0-5][0-9]/.test(document.body.innerText)
                && document.activeElement === document.querySelector('h1')""")
            assert not messages(unknown)
            resend(unknown, expected=429)
            assert account_state(identifier) == "true:Active" and account_state(other_id) == "false:PendingVerification"
            await check_layout("resent")
            await open_page("/forgot-password")
            await until("document.querySelector('form button')?.disabled === false", "Password recovery did not hydrate")
            await evaluate(f"""
              document.querySelector('input[name=email]').value = {json.dumps(email)};
              document.querySelector('form button').click();
            """)
            await until("document.querySelector('h1')?.textContent === 'Check your inbox'", "Reset mail acknowledgement missing")
            reset = reset_message(email)
            await open_page("/reset-password?" + urlencode(reset))
            await until("!!document.querySelector('input[name=newPassword]') && location.search === ''", "Reset form did not capture its URL token")
            fresh = password()
            await evaluate(f"""
              document.querySelector('input[name=newPassword]').value = {json.dumps(fresh)};
              document.querySelector('input[name=confirmPassword]').value = {json.dumps(fresh)};
              document.querySelector('form button:not([type])').click();
            """)
            await until("document.querySelector('h1')?.textContent === 'Password reset'", "Browser password reset failed")
            fields["password"] = fresh
            print("PASS browser forgot password, Mailpit reset link, URL cleanup and password reset")

            print("PASS browser registration, keyboard, explicit verification, retry, replay, recovery, generic resend and cooldown")
            print("PASS six verification states at all nine requested sizes plus mobile landscape")
            await test_workspace(open_page, until, evaluate, command, email, fields["password"])
    finally:
        chrome.terminate()
        try:
            chrome.wait(timeout=15)
        except subprocess.TimeoutExpired:
            chrome.kill()
            chrome.wait(timeout=15)


if __name__ == "__main__":
    with tempfile.TemporaryDirectory(prefix="konaki-verification-chrome-", ignore_cleanup_errors=True) as directory:
        asyncio.run(browser_test(directory, workspace_only="--workspace-only" in sys.argv,
                                 pricing_only="--pricing-only" in sys.argv))
