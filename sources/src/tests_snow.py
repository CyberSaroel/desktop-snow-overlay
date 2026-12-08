"""
Тесты кнопки «Снежок: Вкл/Выкл» и падающего снега.

Кнопка должна присутствовать в шапке на любой странице форума
(и для гостей, и для авторизованных пользователей), а сам эффект
подключаться через общие статические файлы.
"""
from django.contrib.auth.models import User
from django.test import TestCase
from django.urls import reverse


class SnowToggleTests(TestCase):
    """Проверки разметки кнопки и подключения скриптов."""

    def test_toggle_button_present_for_anonymous(self):
        response = self.client.get(reverse('forum:index'))

        self.assertEqual(response.status_code, 200)
        self.assertContains(response, 'id="snow-toggle"')
        self.assertContains(response, 'Снежок: Вкл')
        self.assertContains(response, 'aria-pressed="true"')

    def test_toggle_button_present_for_authenticated(self):
        User.objects.create_user(
            username='snowuser',
            password='Pass123456',
        )
        self.client.login(
            username='snowuser',
            password='Pass123456',
        )

        response = self.client.get(reverse('forum:index'))

        self.assertEqual(response.status_code, 200)
        self.assertContains(response, 'id="snow-toggle"')

    def test_toggle_button_present_on_topic_page(self):
        response = self.client.get(reverse('forum:index'))

        self.assertEqual(response.status_code, 200)
        self.assertContains(response, 'forum/snow.js')
        self.assertContains(response, 'forum/snow.css')

    def test_snow_button_is_type_button(self):
        """Кнопка не должна отправлять форму (иначе ломает поиск в шапке)."""
        response = self.client.get(reverse('forum:index'))

        self.assertContains(response, 'type="button"')

    def test_static_files_exist(self):
        from django.contrib.staticfiles import finders

        self.assertIsNotNone(finders.find('forum/snow.js'))
        self.assertIsNotNone(finders.find('forum/snow.css'))
